using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Claims.Api.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Database objects EF Core cannot model: the partitioned, append-only audit log (ADR 0007), the outbox
    /// wake-up trigger (ADR 0006) and the claim_financials view (DESIGN §3.5).
    /// </summary>
    public partial class AuditOutboxAndViews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---- Audit log: monthly range partitions on occurred_at; PK must include the partition key. ----
            migrationBuilder.Sql("""
                CREATE TABLE audit_log (
                    id              bigint GENERATED ALWAYS AS IDENTITY,
                    occurred_at     timestamp with time zone NOT NULL,
                    actor_id        uuid NULL,
                    actor_role      varchar(40) NULL,
                    action          varchar(100) NOT NULL,
                    entity_type     varchar(100) NOT NULL,
                    entity_id       varchar(100) NOT NULL,
                    claim_id        uuid NULL,
                    correlation_id  varchar(100) NULL,
                    reason          varchar(1000) NULL,
                    before          jsonb NULL,
                    after           jsonb NULL,
                    prev_hash       varchar(64) NULL,
                    hash            varchar(64) NULL,
                    CONSTRAINT pk_audit_log PRIMARY KEY (id, occurred_at)
                ) PARTITION BY RANGE (occurred_at);

                -- Rows outside the pre-created months land here instead of failing the business transaction.
                CREATE TABLE audit_log_default PARTITION OF audit_log DEFAULT;

                CREATE INDEX ix_audit_log_claim_id_occurred_at ON audit_log (claim_id, occurred_at);
                """);

            // Monthly partitions. In production a scheduled job keeps creating partitions ahead of time.
            migrationBuilder.Sql("""
                CREATE FUNCTION create_audit_log_partition(month_start date) RETURNS void
                LANGUAGE plpgsql AS $$
                DECLARE
                    partition_name text := format('audit_log_%s', to_char(month_start, 'YYYY_MM'));
                BEGIN
                    EXECUTE format(
                        'CREATE TABLE IF NOT EXISTS %I PARTITION OF audit_log FOR VALUES FROM (%L) TO (%L)',
                        partition_name, month_start, (month_start + interval '1 month')::date);
                END;
                $$;

                SELECT create_audit_log_partition(m::date)
                FROM generate_series(date '2025-01-01', date '2027-12-01', interval '1 month') AS m;
                """);

            // Append-only: block UPDATE, DELETE and TRUNCATE for every role, including the table owner.
            migrationBuilder.Sql("""
                CREATE FUNCTION audit_log_block_mutation() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'audit_log is append-only: % is not allowed', TG_OP
                        USING ERRCODE = 'insufficient_privilege';
                END;
                $$;

                CREATE TRIGGER trg_audit_log_no_update_delete
                    BEFORE UPDATE OR DELETE ON audit_log
                    FOR EACH ROW EXECUTE FUNCTION audit_log_block_mutation();

                CREATE TRIGGER trg_audit_log_no_truncate
                    BEFORE TRUNCATE ON audit_log
                    FOR EACH STATEMENT EXECUTE FUNCTION audit_log_block_mutation();
                """);

            // ---- Outbox: wake the worker after each insert statement. A hint only; the worker also polls. ----
            migrationBuilder.Sql("""
                CREATE FUNCTION notify_outbox() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM pg_notify('outbox', '');
                    RETURN NULL;
                END;
                $$;

                CREATE TRIGGER trg_outbox_messages_notify
                    AFTER INSERT ON outbox_messages
                    FOR EACH STATEMENT EXECUTE FUNCTION notify_outbox();
                """);

            // ---- Outstanding liability per claim and category: approved reserves − payments. ----
            migrationBuilder.Sql("""
                CREATE VIEW claim_financials AS
                WITH reserves AS (
                    SELECT claim_id, category, currency,
                           SUM(amount_delta) FILTER (WHERE status = 'Approved')        AS approved,
                           SUM(amount_delta) FILTER (WHERE status = 'PendingApproval') AS pending
                    FROM reserve_transactions
                    GROUP BY claim_id, category, currency
                ),
                paid AS (
                    SELECT claim_id, category, currency, SUM(amount) AS paid
                    FROM payments
                    GROUP BY claim_id, category, currency
                )
                SELECT COALESCE(r.claim_id, p.claim_id)                          AS claim_id,
                       COALESCE(r.category, p.category)                          AS category,
                       COALESCE(r.currency, p.currency)                          AS currency,
                       COALESCE(r.approved, 0)::numeric(18,2)                    AS approved_reserve,
                       COALESCE(r.pending, 0)::numeric(18,2)                     AS pending_reserve,
                       COALESCE(p.paid, 0)::numeric(18,2)                        AS paid,
                       (COALESCE(r.approved, 0) - COALESCE(p.paid, 0))::numeric(18,2) AS outstanding
                FROM reserves r
                FULL OUTER JOIN paid p ON p.claim_id = r.claim_id AND p.category = r.category;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP VIEW IF EXISTS claim_financials;
                DROP TRIGGER IF EXISTS trg_outbox_messages_notify ON outbox_messages;
                DROP FUNCTION IF EXISTS notify_outbox();
                DROP TABLE IF EXISTS audit_log CASCADE;
                DROP FUNCTION IF EXISTS audit_log_block_mutation();
                DROP FUNCTION IF EXISTS create_audit_log_partition(date);
                """);
        }
    }
}
