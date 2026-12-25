/* FRESH sample data for 9RT Pharmacy. All people and companies are made up.
   WARNING: this ERASES everything in pharmacy_9rt and fills it again. Other databases are not touched. */
USE pharmacy_9rt;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'pharmacy_9rt'
BEGIN
    PRINT 'Stopped: the database pharmacy_9rt was not found. Nothing was changed.';
    RETURN;
END

BEGIN TRANSACTION;

DELETE FROM dbo.Payments;      DELETE FROM dbo.SalesItems;  DELETE FROM dbo.Sales;
DELETE FROM dbo.PurchaseItems; DELETE FROM dbo.Purchases;   DELETE FROM dbo.Prescriptions;
DELETE FROM dbo.Stock;         DELETE FROM dbo.Medicines;   DELETE FROM dbo.Categories;
DELETE FROM dbo.Suppliers;     DELETE FROM dbo.Customers;   DELETE FROM dbo.Staff;
DELETE FROM dbo.Users;

INSERT INTO dbo.Categories (CategoryName, Description)
SELECT v.n, v.d FROM (VALUES
 (N'Pain Relief', N'Painkillers and fever reducers'), (N'Antibiotics', N'Prescription antibiotics'),
 (N'Vitamins', N'Vitamins and supplements'), (N'Gastric', N'Acidity and stomach care'),
 (N'Allergy', N'Antihistamines'), (N'Diabetes', N'Blood sugar control'),
 (N'Heart & Pressure', N'Blood pressure and heart'), (N'First Aid', N'Daily care items')) v(n, d)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Categories c WHERE c.CategoryName = v.n);

/* name, generic, category, price, prescription, quantity, days until expiry */
DECLARE @m TABLE (n NVARCHAR(100), g NVARCHAR(100), c NVARCHAR(50), p DECIMAL(10,2), rx BIT, q INT, d INT);
INSERT INTO @m VALUES
 (N'Napa 500',N'Paracetamol',N'Pain Relief',1.20,0,400,365),
 (N'Zimax 500',N'Azithromycin',N'Antibiotics',35.00,1,100,365),
 (N'Ceevit 250',N'Vitamin C',N'Vitamins',2.00,0,250,365),
 (N'Napa Extra',N'Paracetamol + Caffeine',N'Pain Relief',2.50,0,450,500),
 (N'Ace 500',N'Paracetamol',N'Pain Relief',1.20,0,320,420),
 (N'Flexi 100',N'Aceclofenac',N'Pain Relief',4.00,0,8,300),
 (N'Seclo 20',N'Omeprazole',N'Gastric',6.00,0,500,600),
 (N'Sergel 20',N'Esomeprazole',N'Gastric',7.00,0,260,380),
 (N'Antacid Plus',N'Aluminium + Magnesium Hydroxide',N'Gastric',2.00,0,6,200),
 (N'Alatrol 10',N'Cetirizine',N'Allergy',3.00,0,180,450),
 (N'Fexo 120',N'Fexofenadine',N'Allergy',8.00,0,140,25),
 (N'Comet 500',N'Metformin',N'Diabetes',5.00,1,300,520),
 (N'Osartil 50',N'Losartan',N'Heart & Pressure',8.00,1,220,480),
 (N'Amdocal 5',N'Amlodipine',N'Heart & Pressure',6.00,1,9,350),
 (N'Cef-3 200',N'Cefixime',N'Antibiotics',45.00,1,90,270),
 (N'Ciprocin 500',N'Ciprofloxacin',N'Antibiotics',15.00,1,120,-12),
 (N'Calbo D',N'Calcium + Vitamin D3',N'Vitamins',7.00,0,200,540),
 (N'Zinc 20',N'Zinc Sulfate',N'Vitamins',3.00,0,160,18),
 (N'ORSaline-N',N'Oral Rehydration Salts',N'First Aid',6.00,0,600,700),
 (N'Savlon Antiseptic 100ml',N'Chlorhexidine + Cetrimide',N'First Aid',45.00,0,40,800),
 (N'Hexisol Hand Rub',N'Chlorhexidine + Alcohol',N'First Aid',130.00,0,5,600);

INSERT INTO dbo.Medicines (CategoryID, MedicineName, GenericName, Price, RequiresPrescription)
SELECT c.CategoryID, m.n, m.g, m.p, m.rx FROM @m m JOIN dbo.Categories c ON c.CategoryName = m.c
WHERE NOT EXISTS (SELECT 1 FROM dbo.Medicines x WHERE x.MedicineName = m.n);

INSERT INTO dbo.Stock (MedicineID, BatchNo, Quantity, ExpiryDate)
SELECT x.MedicineID, N'S101', m.q, DATEADD(DAY, m.d, CAST(GETDATE() AS DATE))
FROM @m m JOIN dbo.Medicines x ON x.MedicineName = m.n
WHERE NOT EXISTS (SELECT 1 FROM dbo.Stock s WHERE s.MedicineID = x.MedicineID AND s.BatchNo = N'S101');

INSERT INTO dbo.Suppliers (SupplierName, Phone, Email, Address) VALUES
 (N'Dhaka Medi Distributors','01700000101',N'sales@dhakamedi.example',N'Mitford Road, Dhaka'),
 (N'Padma Pharma Supply','01800000102',N'order@padmapharma.example',N'Tejgaon, Dhaka'),
 (N'Meghna Health Traders','01900000103',N'info@meghnahealth.example',N'Uttara, Dhaka'),
 (N'Surma Surgical House','01600000104',N'hello@surmasurgical.example',N'Mirpur 10, Dhaka');

/* username, password, role, full name, phone, address */
DECLARE @u TABLE (u NVARCHAR(50), p VARCHAR(50), r VARCHAR(20), n NVARCHAR(100), ph VARCHAR(20), a NVARCHAR(255));
INSERT INTO @u VALUES
 (N'admin','admin123','Admin',N'9RT Admin','01700000200',NULL),
 (N'monon','pharma123','Pharmacist',N'Monon','01700000201',NULL),
 (N'cashier','cashier123','Cashier',N'9RT Cashier','01700000203',NULL),
 (N'sabbir','cashier123','Cashier',N'Sabbir Hossain','01700000202',NULL),
 (N'rahim','customer123','Customer',N'Abdur Rahim','01700000301',N'Bashundhara, Dhaka'),
 (N'farzana','customer123','Customer',N'Farzana Akter','01700000302',N'Banani, Dhaka'),
 (N'tanvir','customer123','Customer',N'Tanvir Ahmed','01700000303',N'Dhanmondi, Dhaka'),
 (N'mitu','customer123','Customer',N'Mitu Sultana','01700000304',N'Mohakhali, Dhaka'),
 (N'arif','customer123','Customer',N'Arif Chowdhury','01700000305',N'Khilkhet, Dhaka');

INSERT INTO dbo.Users (Username, PasswordHash, Role)
SELECT u, LOWER(CONVERT(VARCHAR(64), HASHBYTES('SHA2_256', p), 2)), r FROM @u s
WHERE NOT EXISTS (SELECT 1 FROM dbo.Users x WHERE x.Username = s.u);

INSERT INTO dbo.Staff (UserID, FullName, Phone)
SELECT x.UserID, s.n, s.ph FROM @u s JOIN dbo.Users x ON x.Username = s.u AND x.Role = s.r
WHERE s.r <> 'Customer' AND NOT EXISTS (SELECT 1 FROM dbo.Staff t WHERE t.UserID = x.UserID);

INSERT INTO dbo.Customers (UserID, FullName, Phone, Address)
SELECT x.UserID, s.n, s.ph, s.a FROM @u s JOIN dbo.Users x ON x.Username = s.u AND x.Role = s.r
WHERE s.r = 'Customer' AND NOT EXISTS (SELECT 1 FROM dbo.Customers t WHERE t.UserID = x.UserID);

DECLARE @admin INT, @pharm INT, @cash INT;
SELECT @admin = s.StaffID FROM dbo.Staff s JOIN dbo.Users u ON u.UserID = s.UserID WHERE u.Username = N'admin';
SELECT @pharm = s.StaffID FROM dbo.Staff s JOIN dbo.Users u ON u.UserID = s.UserID WHERE u.Username = N'monon';
SELECT @cash  = s.StaffID FROM dbo.Staff s JOIN dbo.Users u ON u.UserID = s.UserID WHERE u.Username = N'cashier';

INSERT INTO dbo.Prescriptions (CustomerID, DoctorName, IssueDate, Notes, Status, VerifiedBy, VerifiedDate)
SELECT c.CustomerID, v.doc, DATEADD(DAY, -v.ago, CAST(GETDATE() AS DATE)), v.note, v.st,
       CASE WHEN v.st = 'Pending' THEN NULL ELSE @pharm END,
       CASE WHEN v.st = 'Pending' THEN NULL ELSE GETDATE() END
FROM (VALUES
 (N'rahim',N'Dr. Kamrul Islam',3,N'Diabetes follow-up','Verified'),
 (N'farzana',N'Dr. Sharmin Haque',1,N'Fever and infection','Pending'),
 (N'tanvir',N'Dr. Mahmud Hasan',2,N'Blood pressure','Pending'),
 (N'mitu',N'Dr. Rumana Kabir',40,N'Old prescription','Rejected')) v(u, doc, ago, note, st)
JOIN dbo.Users us ON us.Username = v.u
JOIN dbo.Customers c ON c.UserID = us.UserID;

DECLARE @po TABLE (sup NVARCHAR(100), ago INT, st VARCHAR(20), med NVARCHAR(100), qty INT, cost DECIMAL(10,2));
INSERT INTO @po VALUES
 (N'Dhaka Medi Distributors',12,'Received',N'Seclo 20',500,4.50),
 (N'Padma Pharma Supply',3,'Approved',N'Flexi 100',200,3.00),
 (N'Meghna Health Traders',1,'Pending',N'Amdocal 5',150,4.50),
 (N'Surma Surgical House',6,'Rejected',N'Hexisol Hand Rub',300,100.00);

DECLARE @sup NVARCHAR(100), @ago INT, @st VARCHAR(20), @med NVARCHAR(100), @qty INT, @cost DECIMAL(10,2), @id INT;
WHILE EXISTS (SELECT 1 FROM @po)
BEGIN
    SELECT TOP 1 @sup = sup, @ago = ago, @st = st, @med = med, @qty = qty, @cost = cost FROM @po;
    INSERT INTO dbo.Purchases (SupplierID, RequestedBy, ApprovedBy, PurchaseDate, Status, DecisionDate, ReceivedDate)
    SELECT SupplierID, @pharm, CASE WHEN @st = 'Pending' THEN NULL ELSE @admin END,
           DATEADD(DAY, -@ago, CAST(GETDATE() AS DATE)), @st,
           CASE WHEN @st = 'Pending' THEN NULL ELSE GETDATE() END,
           CASE WHEN @st = 'Received' THEN CAST(GETDATE() AS DATE) END
    FROM dbo.Suppliers WHERE SupplierName = @sup;
    SET @id = SCOPE_IDENTITY();
    INSERT INTO dbo.PurchaseItems (PurchaseID, MedicineID, Quantity, UnitCost)
    SELECT @id, MedicineID, @qty, @cost FROM dbo.Medicines WHERE MedicineName = @med;
    DELETE FROM @po WHERE sup = @sup;
END

/* 42 sales over the last 7 days, using medicines that need no prescription */
DECLARE @otc TABLE (k INT IDENTITY(0,1), MedicineID INT, Price DECIMAL(10,2));
INSERT INTO @otc (MedicineID, Price)
SELECT MedicineID, Price FROM dbo.Medicines WHERE RequiresPrescription = 0 AND IsActive = 1;
DECLARE @count INT = (SELECT COUNT(*) FROM @otc), @i INT = 0, @day INT, @when DATETIME;

WHILE @i < 42
BEGIN
    SET @day = @i % 7;
    SET @when = CASE WHEN @day = 0 THEN DATEADD(MINUTE, -(@i * 3), GETDATE())
                ELSE DATEADD(MINUTE, 600 + @i * 11, CAST(CAST(DATEADD(DAY, -@day, GETDATE()) AS DATE) AS DATETIME)) END;
    INSERT INTO dbo.Sales (CustomerID, StaffID, SalesDate)
    VALUES ((SELECT TOP 1 CustomerID FROM dbo.Customers WHERE @i % 3 = 0 ORDER BY (CustomerID + @i) % 5), @cash, @when);
    SET @id = SCOPE_IDENTITY();

    INSERT INTO dbo.SalesItems (SaleID, MedicineID, Quantity, UnitPrice)
    SELECT @id, MedicineID, 2 + (@i * 3 + k) % 9, Price FROM @otc
    WHERE k IN (@i % @count, (@i + 5) % @count);

    INSERT INTO dbo.Payments (SaleID, Method, AmountPaid, PaymentDate)
    SELECT @id, CASE @i % 3 WHEN 0 THEN 'Cash' WHEN 1 THEN 'Mobile' ELSE 'Card' END,
           SUM(Quantity * UnitPrice), @when
    FROM dbo.SalesItems WHERE SaleID = @id;
    SET @i += 1;
END

COMMIT TRANSACTION;
PRINT 'Fresh sample data added.';
GO
