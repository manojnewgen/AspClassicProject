-- SQL Migration: Setup Okta Group Mappings and Session Extensions

-- 1. Create OktaGroupMappings Table
IF OBJECT_ID('dbo.OktaGroupMappings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OktaGroupMappings (
        GroupName VARCHAR(100) PRIMARY KEY,
        UserType VARCHAR(20) NOT NULL, -- 'Internal' or 'External'
        Description NVARCHAR(256) NULL,
        CreatedAt DATETIME DEFAULT GETDATE()
    );

    INSERT INTO dbo.OktaGroupMappings (GroupName, UserType)
    VALUES 
    ('Employees', 'Internal'),
    ('Corporate', 'Internal'),
    ('IT', 'Internal'),
    ('HR', 'Internal'),
    ('ExternalUsers', 'External'),
    ('Partners', 'External'),
    ('Vendors', 'External');
END

-- 2. Extend WebSessions Table with Derived Fields
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.WebSessions') AND name = 'Email')
BEGIN
    ALTER TABLE dbo.WebSessions ADD
        Email VARCHAR(256) NULL,
        UserType VARCHAR(20) NULL DEFAULT 'External',
        DisplayName NVARCHAR(200) NULL;
END
