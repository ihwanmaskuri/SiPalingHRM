/* =====================================================================
   01_patch_tinyint1_to_bit.sql
   Patch skema db_orangehrm (hasil konversi MySQL -> MSSQL).
   Kolom MySQL tinyint(1) (boolean) terkonversi menjadi smallint.
   Script ini mengubahnya menjadi BIT agar bisa dipetakan ke bool
   oleh EF Core / EF6. Default constraint dipertahankan (nama & nilai).
   - Idempotent: kolom yang sudah BIT dilewati.
   - Jalankan SEBELUM 02_seed_data.sql.
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @schema sysname = N'orangehrm_db';

DECLARE @cols TABLE (t sysname, c sysname);
INSERT @cols VALUES
('abstract_display_field','is_value_list'),('abstract_display_field','is_encrypted'),('abstract_display_field','is_meta'),
('ohrm_claim_event','status'),('ohrm_claim_event','is_deleted'),
('ohrm_composite_display_field','is_value_list'),('ohrm_composite_display_field','is_encrypted'),('ohrm_composite_display_field','is_meta'),
('ohrm_customer','is_deleted'),
('ohrm_display_field','is_value_list'),('ohrm_display_field','is_encrypted'),('ohrm_display_field','is_meta'),
('ohrm_display_field_group','is_list'),('ohrm_enforce_password','expired'),('ohrm_expense','is_deleted'),
('ohrm_expense_type','status'),('ohrm_expense_type','is_deleted'),('ohrm_job_candidate','consent_to_keep_data'),
('ohrm_job_title','is_deleted'),('ohrm_job_vacancy','status'),('ohrm_job_vacancy','published_in_feed'),
('ohrm_leave_entitlement','deleted'),('ohrm_leave_entitlement_type','is_editable'),
('ohrm_leave_type','deleted'),('ohrm_leave_type','exclude_in_reports_if_no_entitlement'),
('ohrm_login','user_role_predefined'),('ohrm_oauth2_access_token','revoked'),('ohrm_oauth2_authorization_code','revoked'),
('ohrm_oauth2_client','is_confidential'),('ohrm_oauth2_client','enabled'),('ohrm_oauth2_refresh_token','revoked'),
('ohrm_oauth_scope','is_default'),('ohrm_openid_provider','status'),('ohrm_project','is_deleted'),
('ohrm_project_activity','is_deleted'),('ohrm_report','use_filter_field'),('ohrm_reset_password','expired'),
('ohrm_summary_display_field','is_value_list'),('ohrm_theme','show_social_media_icons'),
('ohrm_user','deleted'),('ohrm_user','status'),('ohrm_user_role','is_assignable'),('ohrm_user_role','is_predefined'),
('ohrm_user_role_screen','can_read'),('ohrm_user_role_screen','can_create'),('ohrm_user_role_screen','can_update'),
('ohrm_user_role_screen','can_delete'),('ohrm_workspace_notification_registration','is_active');

DECLARE @t sysname, @c sysname, @nullable bit, @df sysname, @dfdef nvarchar(max),
        @full nvarchar(600), @sql nvarchar(max), @done int = 0, @skip int = 0;

DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT x.t, x.c, col.is_nullable, d.name, d.definition
    FROM @cols x
    JOIN sys.columns col ON col.object_id = OBJECT_ID(QUOTENAME(@schema) + N'.' + QUOTENAME(x.t)) AND col.name = x.c
    LEFT JOIN sys.default_constraints d ON d.object_id = col.default_object_id
    WHERE TYPE_NAME(col.system_type_id) IN (N'smallint', N'tinyint', N'int');

BEGIN TRAN;
OPEN cur;
FETCH NEXT FROM cur INTO @t, @c, @nullable, @df, @dfdef;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @full = QUOTENAME(@schema) + N'.' + QUOTENAME(@t);

    -- Validasi: data harus 0/1/NULL
    SET @sql = N'IF EXISTS (SELECT 1 FROM ' + @full + N' WHERE ' + QUOTENAME(@c) + N' NOT IN (0,1)) '
             + N'RAISERROR(''Nilai non-boolean di ' + @t + N'.' + @c + N''',16,1);';
    EXEC (@sql);

    IF @df IS NOT NULL
    BEGIN
        SET @sql = N'ALTER TABLE ' + @full + N' DROP CONSTRAINT ' + QUOTENAME(@df) + N';';
        EXEC (@sql);
    END

    SET @sql = N'ALTER TABLE ' + @full + N' ALTER COLUMN ' + QUOTENAME(@c) + N' bit '
             + CASE WHEN @nullable = 1 THEN N'NULL' ELSE N'NOT NULL' END + N';';
    EXEC (@sql);

    IF @df IS NOT NULL
    BEGIN
        SET @sql = N'ALTER TABLE ' + @full + N' ADD CONSTRAINT ' + QUOTENAME(@df)
                 + N' DEFAULT ' + @dfdef + N' FOR ' + QUOTENAME(@c) + N';';
        EXEC (@sql);
    END

    SET @done += 1;
    FETCH NEXT FROM cur INTO @t, @c, @nullable, @df, @dfdef;
END
CLOSE cur; DEALLOCATE cur;
COMMIT;

SELECT @done AS kolom_dikonversi_ke_bit,
       (SELECT COUNT(*) FROM @cols x JOIN sys.columns col
          ON col.object_id = OBJECT_ID(QUOTENAME(@schema) + N'.' + QUOTENAME(x.t)) AND col.name = x.c
        WHERE col.system_type_id = 104) AS total_kolom_bit_sekarang;
