SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.admin_recovery_codes', N'U') IS NOT NULL
BEGIN
    DECLARE @recoveryCount int = 0;
    EXEC sp_executesql N'SELECT @cnt = COUNT(*) FROM dbo.admin_recovery_codes', N'@cnt int OUTPUT', @cnt = @recoveryCount OUTPUT;
    IF @recoveryCount > 0
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50001, 'Refusing to drop dbo.admin_recovery_codes: legacy recovery code rows remain.', 1;
    END
END

IF COL_LENGTH(N'dbo.admin_users', N'mfa_secret_protected') IS NOT NULL
   OR COL_LENGTH(N'dbo.admin_users', N'mfa_confirmed') IS NOT NULL
   OR COL_LENGTH(N'dbo.admin_users', N'mfa_last_counter') IS NOT NULL
BEGIN
    DECLARE @mfaSql nvarchar(max) = N'SELECT @cnt = COUNT(*) FROM dbo.admin_users WHERE 1 = 0';
    IF COL_LENGTH(N'dbo.admin_users', N'mfa_secret_protected') IS NOT NULL
        SET @mfaSql += N' OR mfa_secret_protected IS NOT NULL';
    IF COL_LENGTH(N'dbo.admin_users', N'mfa_confirmed') IS NOT NULL
        SET @mfaSql += N' OR mfa_confirmed = 1';
    IF COL_LENGTH(N'dbo.admin_users', N'mfa_last_counter') IS NOT NULL
        SET @mfaSql += N' OR mfa_last_counter IS NOT NULL';

    DECLARE @mfaCount int = 0;
    EXEC sp_executesql @mfaSql, N'@cnt int OUTPUT', @cnt = @mfaCount OUTPUT;
    IF @mfaCount > 0
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50002, 'Refusing to drop legacy MFA columns on dbo.admin_users: populated MFA state remains.', 1;
    END
END

IF OBJECT_ID(N'dbo.admin_recovery_codes', N'U') IS NOT NULL
    DROP TABLE dbo.admin_recovery_codes;

DECLARE @defaultConstraint sysname;
SELECT @defaultConstraint = dc.name
FROM sys.default_constraints dc
INNER JOIN sys.columns c
    ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
WHERE dc.parent_object_id = OBJECT_ID(N'dbo.admin_users')
  AND c.name = N'mfa_confirmed';

IF @defaultConstraint IS NOT NULL
BEGIN
    DECLARE @dropConstraintSql nvarchar(max) = N'ALTER TABLE dbo.admin_users DROP CONSTRAINT ' + QUOTENAME(@defaultConstraint);
    EXEC sp_executesql @dropConstraintSql;
END

IF COL_LENGTH(N'dbo.admin_users', N'mfa_secret_protected') IS NOT NULL
    ALTER TABLE dbo.admin_users DROP COLUMN mfa_secret_protected;

IF COL_LENGTH(N'dbo.admin_users', N'mfa_confirmed') IS NOT NULL
    ALTER TABLE dbo.admin_users DROP COLUMN mfa_confirmed;

IF COL_LENGTH(N'dbo.admin_users', N'mfa_last_counter') IS NOT NULL
    ALTER TABLE dbo.admin_users DROP COLUMN mfa_last_counter;

COMMIT TRANSACTION;
