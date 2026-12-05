-- ============================================================================
-- 01_schema.sql — Core Double-Entry Banking Schema (PostgreSQL 19)
-- Synced with Part 1 Domain Naming Standard
-- ============================================================================

CREATE EXTENSION IF NOT EXISTS pgcrypto;

-- 1. Retail Customers (Bank.Mobile)
CREATE TABLE customers (
    id            UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email         VARCHAR(255) NOT NULL UNIQUE,
    phone         VARCHAR(32)  NOT NULL UNIQUE,
    full_name     VARCHAR(150) NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    pin_hash      VARCHAR(255) NOT NULL,
    kyc_status    VARCHAR(20)  NOT NULL DEFAULT 'PENDING'
                  CHECK (kyc_status IN ('PENDING', 'APPROVED', 'REJECTED')),
    created_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

-- 2. Internal Bank Employees (Bank.Desktop)
CREATE TABLE bank_employees (
    id            UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    username      VARCHAR(80)  NOT NULL UNIQUE,
    full_name     VARCHAR(150) NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    role          VARCHAR(30)  NOT NULL
                  CHECK (role IN ('BRANCH_TELLER', 'COMPLIANCE_OFFICER', 'SYSTEM_ADMIN')),
    is_active     BOOLEAN      NOT NULL DEFAULT TRUE,
    created_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

-- 3. KYC Verification Queue
CREATE TABLE kyc_verifications (
    id                      UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    customer_id             UUID         NOT NULL UNIQUE REFERENCES customers(id),
    national_id_number      VARCHAR(64)  NOT NULL UNIQUE,
    document_ref            VARCHAR(255) NOT NULL,
    status                  VARCHAR(20)  NOT NULL DEFAULT 'PENDING'
                            CHECK (status IN ('PENDING', 'APPROVED', 'REJECTED')),
    reviewed_by_employee_id UUID         NULL REFERENCES bank_employees(id),
    review_note             TEXT         NULL,
    reviewed_at             TIMESTAMPTZ  NULL,
    created_at              TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

-- 4. Financial Ledger Accounts (Customer Accounts + GL-CASH-VAULT-001)
CREATE TABLE ledger_accounts (
    id             UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    customer_id    UUID          NULL REFERENCES customers(id),
    account_number VARCHAR(32)   NOT NULL UNIQUE,
    account_type   VARCHAR(20)   NOT NULL
                   CHECK (account_type IN ('CUSTOMER', 'SYSTEM_VAULT')),
    status         VARCHAR(20)   NOT NULL DEFAULT 'PENDING_KYC'
                   CHECK (status IN ('PENDING_KYC', 'ACTIVE', 'FROZEN')),
    balance        NUMERIC(18,2) NOT NULL DEFAULT 0.00,
    updated_at     TIMESTAMPTZ   NOT NULL DEFAULT NOW(),
    created_at     TIMESTAMPTZ   NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_customer_non_negative
        CHECK (account_type = 'SYSTEM_VAULT' OR balance >= 0.00),
    CONSTRAINT chk_account_owner_consistency
        CHECK (
            (account_type = 'CUSTOMER' AND customer_id IS NOT NULL)
            OR
            (account_type = 'SYSTEM_VAULT' AND customer_id IS NULL)
        )
);

-- 5. Transaction Journals (Master Receipt Header — Append-Only)
CREATE TABLE transaction_journals (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    reference_code        VARCHAR(40)  NOT NULL UNIQUE,
    tx_type               VARCHAR(24)  NOT NULL
                          CHECK (tx_type IN ('P2P', 'CASH_DEPOSIT', 'CASH_WITHDRAWAL')),
    description           VARCHAR(255) NOT NULL,
    initiated_by_actor_id UUID         NOT NULL,
    actor_type            VARCHAR(20)  NOT NULL
                          CHECK (actor_type IN ('CUSTOMER', 'EMPLOYEE')),
    created_at            TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

-- 6. Double-Entry Ledger Postings (Paired DEBIT/CREDIT Lines — Append-Only)
CREATE TABLE ledger_postings (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    journal_id        UUID          NOT NULL REFERENCES transaction_journals(id),
    ledger_account_id UUID          NOT NULL REFERENCES ledger_accounts(id),
    entry_type        VARCHAR(10)   NOT NULL CHECK (entry_type IN ('DEBIT', 'CREDIT')),
    amount            NUMERIC(18,2) NOT NULL CHECK (amount > 0.00),
    created_at        TIMESTAMPTZ   NOT NULL DEFAULT NOW()
);

-- 7. Idempotency Records (Mobile Retry Deduplication)
CREATE TABLE idempotency_records (
    key             VARCHAR(128) PRIMARY KEY,
    customer_id     UUID         NOT NULL REFERENCES customers(id),
    request_hash    VARCHAR(64)  NOT NULL,
    response_status INT          NOT NULL,
    response_body   JSONB        NOT NULL,
    journal_id      UUID         NULL REFERENCES transaction_journals(id),
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

-- 8. Immutable Forensic Security Audit Logs (Append-Only)
CREATE TABLE security_audit_logs (
    id            BIGSERIAL    PRIMARY KEY,
    actor_id      UUID         NULL,
    actor_role    VARCHAR(30)  NOT NULL,
    action        VARCHAR(50)  NOT NULL,
    target_entity VARCHAR(50)  NOT NULL,
    target_id     VARCHAR(100) NULL,
    ip_address    VARCHAR(45)  NULL,
    metadata      JSONB        NOT NULL DEFAULT '{}'::jsonb,
    created_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

-- ============================================================================
-- Performance & Lookup Indexes
-- ============================================================================
CREATE INDEX idx_ledger_accounts_customer ON ledger_accounts(customer_id);
CREATE INDEX idx_ledger_postings_journal  ON ledger_postings(journal_id);
CREATE INDEX idx_ledger_postings_account  ON ledger_postings(ledger_account_id, created_at DESC);
CREATE INDEX idx_kyc_status               ON kyc_verifications(status);
CREATE INDEX idx_audit_logs_created       ON security_audit_logs(created_at DESC);
CREATE INDEX idx_audit_logs_actor         ON security_audit_logs(actor_id, created_at DESC);

-- ============================================================================
-- Guardrail 1: Deferred Double-Entry Zero-Sum Trigger (Evaluated on COMMIT)
-- ============================================================================
CREATE OR REPLACE FUNCTION fn_verify_journal_balanced()
RETURNS TRIGGER AS $$
DECLARE
    v_debits  NUMERIC(18,2);
    v_credits NUMERIC(18,2);
    v_count   INT;
BEGIN
    SELECT
        COALESCE(SUM(CASE WHEN entry_type = 'DEBIT'  THEN amount ELSE 0 END), 0),
        COALESCE(SUM(CASE WHEN entry_type = 'CREDIT' THEN amount ELSE 0 END), 0),
        COUNT(*)
    INTO v_debits, v_credits, v_count
    FROM ledger_postings
    WHERE journal_id = NEW.journal_id;

    IF v_count < 2 THEN
        RAISE EXCEPTION 'Double-entry violation: Journal % has fewer than 2 postings (%).',
            NEW.journal_id, v_count;
    END IF;

    IF v_debits <> v_credits THEN
        RAISE EXCEPTION 'Double-entry violation: Journal % unbalanced (Debits: %, Credits: %).',
            NEW.journal_id, v_debits, v_credits;
    END IF;

    RETURN NULL;
END;
$$ LANGUAGE plpgsql;

CREATE CONSTRAINT TRIGGER trg_verify_journal_balanced
AFTER INSERT ON ledger_postings
DEFERRABLE INITIALLY DEFERRED
FOR EACH ROW
EXECUTE FUNCTION fn_verify_journal_balanced();

-- ============================================================================
-- Guardrail 2: Append-Only Immutability Trigger
-- ============================================================================
CREATE OR REPLACE FUNCTION fn_prevent_mutation()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'Immutability violation: % is forbidden on append-only table %.',
        TG_OP, TG_TABLE_NAME;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_immutable_journals
BEFORE UPDATE OR DELETE ON transaction_journals
FOR EACH ROW EXECUTE FUNCTION fn_prevent_mutation();

CREATE TRIGGER trg_immutable_postings
BEFORE UPDATE OR DELETE ON ledger_postings
FOR EACH ROW EXECUTE FUNCTION fn_prevent_mutation();

CREATE TRIGGER trg_immutable_audit_logs
BEFORE UPDATE OR DELETE ON security_audit_logs
FOR EACH ROW EXECUTE FUNCTION fn_prevent_mutation();