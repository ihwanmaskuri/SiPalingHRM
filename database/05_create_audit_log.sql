/* =====================================================================
   05_create_audit_log.sql
   Tabel audit log SiPalingHRM (tambahan, bukan bawaan OrangeHRM).
   Aman dijalankan berulang (hanya membuat bila belum ada).
   Selama tabel ini belum ada, aplikasi tetap jalan; audit otomatis nonaktif.
   ===================================================================== */
SET NOCOUNT ON;

IF OBJECT_ID(N'[orangehrm_db].[app_audit_log]', N'U') IS NULL
BEGIN
    CREATE TABLE [orangehrm_db].[app_audit_log] (
        [id]            bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_app_audit_log] PRIMARY KEY,
        [occurred_at]   datetime2(3)   NOT NULL,
        [user_id]       int            NULL,
        [user_name]     nvarchar(100)  NULL,
        [emp_number]    int            NULL,
        [action]        nvarchar(10)   NOT NULL,
        [entity_name]   nvarchar(100)  NOT NULL,
        [table_name]    nvarchar(128)  NULL,
        [entity_key]    nvarchar(200)  NULL,
        [changes]       nvarchar(max)  NULL,
        [ip_address]    nvarchar(45)   NULL,
        [request_path]  nvarchar(400)  NULL
    );
    CREATE INDEX [IX_app_audit_log_occurred_at] ON [orangehrm_db].[app_audit_log] ([occurred_at] DESC);
    CREATE INDEX [IX_app_audit_log_table_key] ON [orangehrm_db].[app_audit_log] ([table_name], [entity_key]);
    CREATE INDEX [IX_app_audit_log_user] ON [orangehrm_db].[app_audit_log] ([user_id], [occurred_at] DESC);
    PRINT N'Tabel app_audit_log dibuat.';
END
ELSE
    PRINT N'Tabel app_audit_log sudah ada.';
