-- 1. New customers start at Level 0 (Pending KYC - cannot transact at all)
ALTER TABLE customers
    ALTER COLUMN account_level SET DEFAULT 0,
    ALTER COLUMN daily_transfer_limit SET DEFAULT 0.00,
    ALTER COLUMN single_transfer_limit SET DEFAULT 0.00;

-- 2. Lock all non-approved customers to Level 0
UPDATE customers
SET account_level = 0,
    daily_transfer_limit = 0.00,
    single_transfer_limit = 0.00
WHERE UPPER(COALESCE(kyc_status, '')) <> 'APPROVED';

-- 3. Set approved customers to Level 1 (Limited: $250/tx, $500/day)
UPDATE customers
SET account_level = 1,
    daily_transfer_limit = 5000.00,
    single_transfer_limit = 1000.00
WHERE UPPER(COALESCE(kyc_status, '')) = 'APPROVED';

-- Optional: Run this line with a specific email if you want a test account on Level 2 (Unlimited) right away
-- UPDATE customers SET account_level = 2, daily_transfer_limit = 999999999.00, single_transfer_limit = 999999999.00 WHERE LOWER(email) = 'yekhant1107@gmail.com';s