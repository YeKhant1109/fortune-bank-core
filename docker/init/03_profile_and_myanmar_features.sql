-- 1. Expand customers table with photo, address & CBM daily transfer limit
ALTER TABLE customers
    ADD COLUMN IF NOT EXISTS profile_photo_base64 TEXT,
    ADD COLUMN IF NOT EXISTS address TEXT NOT NULL DEFAULT 'Yangon, Myanmar',
    ADD COLUMN IF NOT EXISTS daily_transfer_limit NUMERIC(18,2) NOT NULL DEFAULT 5000.00;

-- 2. Maker-Checker Profile Change & Re-Verification Queue
CREATE TABLE IF NOT EXISTS profile_change_requests (
    id                      UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    customer_id             UUID NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
    account_number          VARCHAR(32) NOT NULL,
    requested_full_name     VARCHAR(150) NOT NULL,
    requested_phone         VARCHAR(32) NOT NULL,
    requested_address       TEXT NOT NULL,
    requested_national_id   VARCHAR(64) NOT NULL,
    new_photo_base64        TEXT,
    nrc_photo_base64        TEXT,
    reason                  TEXT NOT NULL DEFAULT 'Customer requested profile update',
    status                  VARCHAR(20) NOT NULL DEFAULT 'PENDING'
                            CHECK (status IN ('PENDING', 'APPROVED', 'REJECTED')),
    review_note             TEXT,
    reviewed_by             UUID REFERENCES bank_employees(id),
    created_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    reviewed_at             TIMESTAMPTZ
);

CREATE INDEX IF NOT EXISTS idx_profile_change_status
    ON profile_change_requests(status, created_at DESC);

-- 3. Safely expand CHECK constraints for Myanmar Bill Pay & Top-Up double-entry support
DO $$
DECLARE
    c_name text;
BEGIN
    FOR c_name IN
        SELECT conname FROM pg_constraint
        WHERE conrelid = 'ledger_accounts'::regclass AND contype = 'c'
          AND pg_get_constraintdef(oid) LIKE '%account_type%'
    LOOP
        EXECUTE format('ALTER TABLE ledger_accounts DROP CONSTRAINT %I', c_name);
    END LOOP;

    ALTER TABLE ledger_accounts
        ADD CONSTRAINT chk_ledger_account_type
        CHECK (account_type IN ('CUSTOMER', 'SYSTEM_VAULT', 'SYSTEM_BILLER'));

    FOR c_name IN
        SELECT conname FROM pg_constraint
        WHERE conrelid = 'transaction_journals'::regclass AND contype = 'c'
          AND pg_get_constraintdef(oid) LIKE '%tx_type%'
    LOOP
        EXECUTE format('ALTER TABLE transaction_journals DROP CONSTRAINT %I', c_name);
    END LOOP;

    ALTER TABLE transaction_journals
    ADD CONSTRAINT chk_journal_tx_type
    CHECK (tx_type IN ('P2P', 'CASH_DEPOSIT', 'CASH_WITHDRAWAL', 'BILL_PAYMENT', 'MOBILE_TOPUP'));
END $$;

-- 4. Seed System Biller Settlement GL Account (keeps global Debits = Credits balanced)
INSERT INTO ledger_accounts (account_number, account_type, status, balance)
VALUES ('GL-BILLER-POOL-001', 'SYSTEM_BILLER', 'ACTIVE', 0.00)
ON CONFLICT (account_number) DO NOTHING;