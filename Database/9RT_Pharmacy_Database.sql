/* =====================================================================
   9RT Pharmacy - database for Microsoft SQL Server (2016 or newer)
   How to run: open this file in SQL Server Management Studio and press F5.
   Safe to run again: it only creates what is missing and never deletes data.
   ===================================================================== */
IF DB_ID(N'pharmacy_9rt') IS NULL
    CREATE DATABASE pharmacy_9rt;
GO
USE pharmacy_9rt;
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    UserID        INT IDENTITY(1,1) PRIMARY KEY,
    Username      NVARCHAR(50)  NOT NULL UNIQUE,
    PasswordHash  VARCHAR(64)   NOT NULL,
    Role          VARCHAR(20)   NOT NULL CHECK (Role IN ('Admin','Pharmacist','Cashier','Customer')),
    IsActive      BIT           NOT NULL DEFAULT 1
);
GO
IF OBJECT_ID(N'dbo.Staff', N'U') IS NULL
CREATE TABLE dbo.Staff (
    StaffID   INT IDENTITY(1,1) PRIMARY KEY,
    UserID    INT NOT NULL UNIQUE REFERENCES dbo.Users(UserID),
    FullName  NVARCHAR(100) NOT NULL,
    Phone     VARCHAR(20)   NULL,
    Email     NVARCHAR(100) NULL,
    HireDate  DATE          NOT NULL DEFAULT CAST(GETDATE() AS DATE)
);
GO
IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL
CREATE TABLE dbo.Customers (
    CustomerID  INT IDENTITY(1,1) PRIMARY KEY,
    UserID      INT NOT NULL UNIQUE REFERENCES dbo.Users(UserID),
    FullName    NVARCHAR(100) NOT NULL,
    Phone       VARCHAR(20)   NOT NULL,
    Email       NVARCHAR(100) NULL,
    Address     NVARCHAR(255) NULL
);
GO
IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL
CREATE TABLE dbo.Categories (
    CategoryID    INT IDENTITY(1,1) PRIMARY KEY,
    CategoryName  NVARCHAR(50)  NOT NULL UNIQUE,
    Description   NVARCHAR(500) NULL
);
GO
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
CREATE TABLE dbo.Suppliers (
    SupplierID    INT IDENTITY(1,1) PRIMARY KEY,
    SupplierName  NVARCHAR(100) NOT NULL UNIQUE,
    Phone         VARCHAR(20)   NULL,
    Email         NVARCHAR(100) NULL,
    Address       NVARCHAR(255) NULL,
    IsActive      BIT           NOT NULL DEFAULT 1
);
GO
IF OBJECT_ID(N'dbo.Medicines', N'U') IS NULL
CREATE TABLE dbo.Medicines (
    MedicineID            INT IDENTITY(1,1) PRIMARY KEY,
    CategoryID            INT NOT NULL REFERENCES dbo.Categories(CategoryID),
    MedicineName          NVARCHAR(100) NOT NULL UNIQUE,
    GenericName           NVARCHAR(100) NULL,
    Price                 DECIMAL(10,2) NOT NULL CHECK (Price >= 0),
    RequiresPrescription  BIT NOT NULL DEFAULT 0,
    ReorderLevel          INT NOT NULL DEFAULT 10,
    IsActive              BIT NOT NULL DEFAULT 1
);
GO
IF OBJECT_ID(N'dbo.Stock', N'U') IS NULL
CREATE TABLE dbo.Stock (
    StockID     INT IDENTITY(1,1) PRIMARY KEY,
    MedicineID  INT NOT NULL REFERENCES dbo.Medicines(MedicineID),
    BatchNo     NVARCHAR(30) NOT NULL,
    Quantity    INT  NOT NULL CHECK (Quantity >= 0),
    ExpiryDate  DATE NOT NULL,
    UNIQUE (MedicineID, BatchNo)
);
GO
IF OBJECT_ID(N'dbo.Prescriptions', N'U') IS NULL
CREATE TABLE dbo.Prescriptions (
    PrescriptionID  INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID      INT NOT NULL REFERENCES dbo.Customers(CustomerID),
    DoctorName      NVARCHAR(100) NOT NULL,
    IssueDate       DATE          NOT NULL,
    ImagePath       NVARCHAR(260) NULL,
    Notes           NVARCHAR(300) NULL,
    Status          VARCHAR(20)   NOT NULL DEFAULT 'Pending'
                    CHECK (Status IN ('Pending','Verified','Rejected')),
    VerifiedBy      INT      NULL REFERENCES dbo.Staff(StaffID),
    VerifiedDate    DATETIME NULL
);
GO
IF OBJECT_ID(N'dbo.Purchases', N'U') IS NULL
CREATE TABLE dbo.Purchases (
    PurchaseID    INT IDENTITY(1,1) PRIMARY KEY,
    SupplierID    INT NOT NULL REFERENCES dbo.Suppliers(SupplierID),
    RequestedBy   INT NOT NULL REFERENCES dbo.Staff(StaffID),
    ApprovedBy    INT NULL REFERENCES dbo.Staff(StaffID),
    PurchaseDate  DATE NOT NULL DEFAULT CAST(GETDATE() AS DATE),
    Status        VARCHAR(20) NOT NULL DEFAULT 'Pending'
                  CHECK (Status IN ('Pending','Approved','Rejected','Received','Cancelled')),
    DecisionDate  DATETIME      NULL,
    AdminNote     NVARCHAR(300) NULL,
    ReceivedDate  DATE          NULL
);
GO
IF OBJECT_ID(N'dbo.PurchaseItems', N'U') IS NULL
CREATE TABLE dbo.PurchaseItems (
    PurchaseItemID  INT IDENTITY(1,1) PRIMARY KEY,
    PurchaseID      INT NOT NULL REFERENCES dbo.Purchases(PurchaseID),
    MedicineID      INT NOT NULL REFERENCES dbo.Medicines(MedicineID),
    Quantity        INT NOT NULL CHECK (Quantity > 0),
    UnitCost        DECIMAL(10,2) NOT NULL CHECK (UnitCost >= 0)
);
GO
IF OBJECT_ID(N'dbo.Sales', N'U') IS NULL
CREATE TABLE dbo.Sales (
    SaleID          INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID      INT NULL REFERENCES dbo.Customers(CustomerID),
    StaffID         INT NOT NULL REFERENCES dbo.Staff(StaffID),
    PrescriptionID  INT NULL REFERENCES dbo.Prescriptions(PrescriptionID),
    SalesDate       DATETIME NOT NULL DEFAULT GETDATE()
);
GO
IF OBJECT_ID(N'dbo.SalesItems', N'U') IS NULL
CREATE TABLE dbo.SalesItems (
    SaleItemID  INT IDENTITY(1,1) PRIMARY KEY,
    SaleID      INT NOT NULL REFERENCES dbo.Sales(SaleID),
    MedicineID  INT NOT NULL REFERENCES dbo.Medicines(MedicineID),
    Quantity    INT NOT NULL CHECK (Quantity > 0),
    UnitPrice   DECIMAL(10,2) NOT NULL
);
GO
IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
CREATE TABLE dbo.Payments (
    PaymentID    INT IDENTITY(1,1) PRIMARY KEY,
    SaleID       INT NOT NULL UNIQUE REFERENCES dbo.Sales(SaleID),
    Method       VARCHAR(20)   NOT NULL CHECK (Method IN ('Cash','Card','Mobile')),
    AmountPaid   DECIMAL(10,2) NOT NULL,
    PaymentDate  DATETIME      NOT NULL DEFAULT GETDATE()
);
GO

/* ---------- Starter logins (change these passwords after first login) ----------
   admin / admin123      pharmacist / pharma123      cashier / cashier123        */
DECLARE @seed TABLE (u NVARCHAR(50), p VARCHAR(50), r VARCHAR(20), n NVARCHAR(100));
INSERT INTO @seed VALUES
 (N'admin','admin123','Admin',N'9RT Admin'),
 (N'pharmacist','pharma123','Pharmacist',N'9RT Pharmacist'),
 (N'cashier','cashier123','Cashier',N'9RT Cashier');

INSERT INTO dbo.Users (Username, PasswordHash, Role)
SELECT u, LOWER(CONVERT(VARCHAR(64), HASHBYTES('SHA2_256', p), 2)), r FROM @seed s
WHERE NOT EXISTS (SELECT 1 FROM dbo.Users x WHERE x.Username = s.u);

INSERT INTO dbo.Staff (UserID, FullName)
SELECT x.UserID, s.n FROM @seed s JOIN dbo.Users x ON x.Username = s.u
WHERE NOT EXISTS (SELECT 1 FROM dbo.Staff t WHERE t.UserID = x.UserID);
GO

/* ---------- Sample data, added only to an empty database ---------- */
IF NOT EXISTS (SELECT 1 FROM dbo.Categories) AND NOT EXISTS (SELECT 1 FROM dbo.Medicines)
BEGIN
    INSERT INTO dbo.Categories (CategoryName, Description) VALUES
     (N'Pain Relief', N'Painkillers and fever reducers'),
     (N'Antibiotics', N'Prescription antibiotics'),
     (N'Vitamins',    N'Vitamins and supplements');

    INSERT INTO dbo.Medicines (CategoryID, MedicineName, GenericName, Price, RequiresPrescription)
    SELECT c.CategoryID, v.name, v.generic, v.price, v.rx
    FROM (VALUES
        (N'Pain Relief', N'Napa 500',    N'Paracetamol', 1.20, 0),
        (N'Antibiotics', N'Zimax 500',   N'Azithromycin', 35.00, 1),
        (N'Vitamins',    N'Ceevit 250',  N'Vitamin C',    2.00, 0)
    ) v(cat, name, generic, price, rx)
    JOIN dbo.Categories c ON c.CategoryName = v.cat;

    INSERT INTO dbo.Stock (MedicineID, BatchNo, Quantity, ExpiryDate)
    SELECT MedicineID, N'B001', 100, DATEADD(YEAR, 1, CAST(GETDATE() AS DATE)) FROM dbo.Medicines;
END
GO
IF NOT EXISTS (SELECT 1 FROM dbo.Suppliers)
    INSERT INTO dbo.Suppliers (SupplierName) VALUES (N'Sample Supplier');
GO
SELECT Username, Role FROM dbo.Users ORDER BY UserID;
GO
