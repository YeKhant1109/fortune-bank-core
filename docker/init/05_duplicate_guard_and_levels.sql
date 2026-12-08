-- 1. Add Level 1 / Level 2 columns (customers already has daily_transfer_limit)
ALTER TABLE customers
    ADD COLUMN IF NOT EXISTS account_level INT NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS single_transfer_limit NUMERIC(18, 2) NOT NULL DEFAULT 250.00;

-- Set Level 1 default daily limit to $500 for non-approved accounts
UPDATE customers
SET account_level = 1,
    daily_transfer_limit = 500.00,
    single_transfer_limit = 250.00
WHERE UPPER(COALESCE(kyc_status, '')) <> 'APPROVED';

-- Upgrade existing KYC-approved customers to Level 2 automatically
UPDATE customers
SET account_level = 2,
    daily_transfer_limit = 25000.00,
    single_transfer_limit = 10000.00
WHERE UPPER(COALESCE(kyc_status, '')) = 'APPROVED';

-- 2. Unique indexes to block duplicate Email, Myanmar Phone, and Myanmar NRC
CREATE UNIQUE INDEX IF NOT EXISTS ux_customers_email_lower
    ON customers (LOWER(TRIM(email)))
    WHERE email IS NOT NULL AND TRIM(email) <> '';

CREATE UNIQUE INDEX IF NOT EXISTS ux_customers_phone_normalized
    ON customers (
        REGEXP_REPLACE(
            REGEXP_REPLACE(TRIM(phone), '[^0-9]', '', 'g'),
            '^09', '959'
        )
    )
    WHERE phone IS NOT NULL AND TRIM(phone) <> '';

CREATE UNIQUE INDEX IF NOT EXISTS ux_kyc_national_id_normalized
    ON kyc_verifications (UPPER(REGEXP_REPLACE(TRIM(national_id_number), '\s+', '', 'g')))
    WHERE national_id_number IS NOT NULL
      AND TRIM(national_id_number) <> ''
      AND UPPER(TRIM(national_id_number)) <> 'N/A';