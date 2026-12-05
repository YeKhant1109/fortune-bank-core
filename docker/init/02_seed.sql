-- ============================================================================
-- 02_seed.sql — Initial Cash Vault, Bank Employees & Sample Retail Customers
-- Note: Placeholder hashes are upgraded to Argon2id by Bank.Api startup seeder in Part 3.
-- ============================================================================

-- 1. General Ledger Branch Cash Vault (Asset Account)
INSERT INTO ledger_accounts (id, customer_id, account_number, account_type, status, balance)
VALUES (
    '00000000-0000-0000-0000-000000000001',
    NULL,
    'GL-CASH-VAULT-001',
    'SYSTEM_VAULT',
    'ACTIVE',
    0.00
);

-- 2. Bank Employees (3 Distinct Roles)
INSERT INTO bank_employees (id, username, full_name, password_hash, role, is_active)
VALUES
    ('11111111-1111-1111-1111-111111111101', 'teller01',     'Kyaw Zin (Branch Teller)',      'DEV_SEED_REPLACE_PART3', 'BRANCH_TELLER',      TRUE),
    ('11111111-1111-1111-1111-111111111102', 'compliance01', 'Su Myat (Compliance Officer)',  'DEV_SEED_REPLACE_PART3', 'COMPLIANCE_OFFICER', TRUE),
    ('11111111-1111-1111-1111-111111111103', 'admin01',      'Min Htet (System Admin)',       'DEV_SEED_REPLACE_PART3', 'SYSTEM_ADMIN',       TRUE);

-- 3. Retail Customers (Alice & Bob = APPROVED, Charlie = PENDING)
INSERT INTO customers (id, email, phone, full_name, password_hash, pin_hash, kyc_status)
VALUES
    ('22222222-2222-2222-2222-222222222201', 'alice@example.com',   '+959100000001', 'Alice Aye',   'DEV_SEED_REPLACE_PART3', 'DEV_PIN_REPLACE_PART3', 'APPROVED'),
    ('22222222-2222-2222-2222-222222222202', 'bob@example.com',     '+959100000002', 'Bob Ba',      'DEV_SEED_REPLACE_PART3', 'DEV_PIN_REPLACE_PART3', 'APPROVED'),
    ('22222222-2222-2222-2222-222222222203', 'charlie@example.com', '+959100000003', 'Charlie Cho', 'DEV_SEED_REPLACE_PART3', 'DEV_PIN_REPLACE_PART3', 'PENDING');

-- 4. Customer Ledger Accounts
INSERT INTO ledger_accounts (id, customer_id, account_number, account_type, status, balance)
VALUES
    ('33333333-3333-3333-3333-333333333301', '22222222-2222-2222-2222-222222222201', '1000-0001', 'CUSTOMER', 'ACTIVE',      0.00),
    ('33333333-3333-3333-3333-333333333302', '22222222-2222-2222-2222-222222222202', '1000-0002', 'CUSTOMER', 'ACTIVE',      0.00),
    ('33333333-3333-3333-3333-333333333303', '22222222-2222-2222-2222-222222222203', '1000-0003', 'CUSTOMER', 'PENDING_KYC', 0.00);

-- 5. Pending KYC Verification Record for Charlie
INSERT INTO kyc_verifications (customer_id, national_id_number, document_ref, status)
VALUES (
    '22222222-2222-2222-2222-222222222203',
    '12/MGT(N)123456',
    'docs/kyc/charlie_nrc_front.jpg',
    'PENDING'
);