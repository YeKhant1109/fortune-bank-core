CREATE TABLE IF NOT EXISTS support_messages (
    id                  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    customer_id         UUID NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
    sender_type         VARCHAR(20) NOT NULL CHECK (sender_type IN ('CUSTOMER', 'AGENT')),
    sender_name         VARCHAR(150) NOT NULL,
    message_text        TEXT NOT NULL,
    is_read_by_agent    BOOLEAN NOT NULL DEFAULT FALSE,
    is_read_by_customer BOOLEAN NOT NULL DEFAULT FALSE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_support_messages_customer_created
    ON support_messages(customer_id, created_at ASC);