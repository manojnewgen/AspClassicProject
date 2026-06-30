-- 1. Create database if it does not exist (run in master context if needed)
-- CREATE DATABASE PortalDB;
-- GO
-- USE PortalDB;
-- GO

-- 2. Create legacy Users table
IF OBJECT_ID('dbo.Users', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        UserId INT IDENTITY(1,1) PRIMARY KEY,
        Username VARCHAR(50) NOT NULL UNIQUE,
        Email VARCHAR(256) NOT NULL UNIQUE,
        FirstName NVARCHAR(100) NULL,
        LastName NVARCHAR(100) NULL,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME DEFAULT GETDATE()
    );

    -- Seed mock database users matching local users
    INSERT INTO dbo.Users (Username, Email, FirstName, LastName, IsActive)
    VALUES 
    ('jdoe', 'john.doe@company.com', 'John', 'Doe', 1),
    ('asmith', 'alice.smith@company.com', 'Alice', 'Smith', 1),
    ('testuser123', 'testuser123@gmail.com', 'Test', 'User', 1);
END
GO

-- 3. Create IdentityProviderMapping table
IF OBJECT_ID('dbo.IdentityProviderMapping', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.IdentityProviderMapping (
        MappingId INT IDENTITY(1,1) PRIMARY KEY,
        LocalUserId INT NOT NULL,
        ProviderName VARCHAR(50) NOT NULL DEFAULT 'Okta',
        ProviderNameID VARCHAR(256) NOT NULL,
        MappedAt DATETIME DEFAULT GETDATE(),
        CONSTRAINT FK_IdPMapping_Users FOREIGN KEY (LocalUserId) REFERENCES dbo.Users(UserId),
        CONSTRAINT UQ_Provider_NameID UNIQUE (ProviderName, ProviderNameID)
    );

    -- Create indexes for performance
    CREATE NONCLUSTERED INDEX IX_IdPMapping_NameID ON dbo.IdentityProviderMapping(ProviderNameID);
END
GO

-- 4. Create PendingUserApprovals table
IF OBJECT_ID('dbo.PendingUserApprovals', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PendingUserApprovals (
        ApprovalId INT IDENTITY(1,1) PRIMARY KEY,
        ProviderName VARCHAR(50) NOT NULL,
        ProviderNameID VARCHAR(256) NOT NULL,
        Email VARCHAR(256) NOT NULL,
        FirstName NVARCHAR(100) NULL,
        LastName NVARCHAR(100) NULL,
        SubmittedAt DATETIME DEFAULT GETDATE(),
        Status VARCHAR(20) DEFAULT 'Pending', -- 'Pending', 'Approved', 'Rejected'
        ApprovedBy VARCHAR(100) NULL,
        ApprovedAt DATETIME NULL
    );
END
GO

-- 5. Create SAMLReplayCache table
IF OBJECT_ID('dbo.SAMLReplayCache', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SAMLReplayCache (
        AssertionId VARCHAR(256) PRIMARY KEY,
        ExpiresAt DATETIME NOT NULL
    );

    CREATE NONCLUSTERED INDEX IX_ReplayCache_ExpiresAt ON dbo.SAMLReplayCache(ExpiresAt);
END
GO

-- 6. Create WebSessions (Single-use token exchange) table
IF OBJECT_ID('dbo.WebSessions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.WebSessions (
        Token VARCHAR(64) PRIMARY KEY,
        Email VARCHAR(256) NOT NULL,
        CreatedAt DATETIME DEFAULT GETDATE(),
        ExpiresAt DATETIME NOT NULL,
        IPAddress VARCHAR(45) NULL,
        UserAgent VARCHAR(512) NULL
    );

    CREATE NONCLUSTERED INDEX IX_WebSessions_ExpiresAt ON dbo.WebSessions(ExpiresAt);
END
GO
