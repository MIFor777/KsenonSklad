CREATE DATABASE KsenonSklad;
GO
USE KsenonSklad;
GO

CREATE TABLE Users (
    Id INT IDENTITY PRIMARY KEY,
    Login NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(64) NOT NULL,
    FullName NVARCHAR(100) NOT NULL,
    Role NVARCHAR(20) NOT NULL
        CHECK (Role IN (N'Администратор', N'Менеджер', N'Кладовщик'))
);

CREATE TABLE Products (
    Id INT IDENTITY PRIMARY KEY,
    Article NVARCHAR(20) NOT NULL UNIQUE,
    Name NVARCHAR(150) NOT NULL,
    Unit NVARCHAR(10) NOT NULL DEFAULT N'шт',
    Price DECIMAL(10,2) NOT NULL DEFAULT 0 CHECK (Price >= 0),
    MinStock INT NOT NULL DEFAULT 0 CHECK (MinStock >= 0)
);

CREATE TABLE Contractors (
    Id INT IDENTITY PRIMARY KEY,
    Name NVARCHAR(150) NOT NULL,
    Inn NVARCHAR(12) NULL,
    Address NVARCHAR(200) NULL,
    Phone NVARCHAR(30) NULL,
    Kind NVARCHAR(20) NOT NULL
        CHECK (Kind IN (N'Поставщик', N'Покупатель'))
);

CREATE TABLE Documents (
    Id INT IDENTITY PRIMARY KEY,
    DocDate DATE NOT NULL,
    DocType NVARCHAR(20) NOT NULL
        CHECK (DocType IN (N'Поступление', N'Реализация')),
    ContractorId INT NOT NULL REFERENCES Contractors(Id),
    UserName NVARCHAR(100) NOT NULL
);

CREATE TABLE DocumentLines (
    Id INT IDENTITY PRIMARY KEY,
    DocumentId INT NOT NULL REFERENCES Documents(Id) ON DELETE CASCADE,
    ProductId INT NOT NULL REFERENCES Products(Id),
    Quantity INT NOT NULL CHECK (Quantity > 0),
    Price DECIMAL(10,2) NOT NULL CHECK (Price >= 0)
);
GO

CREATE VIEW vStock AS
SELECT p.Id, p.Article, p.Name, p.Unit, p.Price, p.MinStock,
       ISNULL(SUM(CASE WHEN d.DocType = N'Поступление'
                       THEN l.Quantity ELSE -l.Quantity END), 0) AS Stock
FROM Products p
LEFT JOIN DocumentLines l ON l.ProductId = p.Id
LEFT JOIN Documents d ON d.Id = l.DocumentId
GROUP BY p.Id, p.Article, p.Name, p.Unit, p.Price, p.MinStock;
GO

INSERT INTO Users (Login, PasswordHash, FullName, Role) VALUES
(N'admin',   CONVERT(NVARCHAR(64), HASHBYTES('SHA2_256', 'admin'), 2),   N'Администратор системы', N'Администратор'),
(N'manager', CONVERT(NVARCHAR(64), HASHBYTES('SHA2_256', 'manager'), 2), N'Менеджер отдела продаж', N'Менеджер'),
(N'sklad',   CONVERT(NVARCHAR(64), HASHBYTES('SHA2_256', 'sklad'), 2),   N'Кладовщик', N'Кладовщик');

INSERT INTO Products (Article, Name, Unit, Price, MinStock) VALUES
(N'SSD-240', N'SSD-накопитель 240 ГБ', N'шт', 2490.00, 5),
(N'RAM-8',   N'Оперативная память DDR4 8 ГБ', N'шт', 1990.00, 5),
(N'KB-01',   N'Клавиатура проводная', N'шт', 690.00, 3),
(N'MS-01',   N'Мышь оптическая', N'шт', 390.00, 5),
(N'CRT-85',  N'Картридж лазерный 85A', N'шт', 850.00, 10),
(N'UTP-5E',  N'Кабель UTP cat.5e', N'м', 25.00, 100);

INSERT INTO Contractors (Name, Inn, Address, Phone, Kind) VALUES
(N'ООО «Поставщик-Тест»', N'0000000001', N'г. Красноярск', N'+7 000 000-00-01', N'Поставщик'),
(N'Розничный покупатель', NULL, NULL, NULL, N'Покупатель'),
(N'МБОУ СОШ (тестовый покупатель)', N'0000000002', N'г. Канск', N'+7 000 000-00-02', N'Покупатель');

INSERT INTO Documents (DocDate, DocType, ContractorId, UserName)
VALUES (CAST(GETDATE() AS DATE), N'Поступление', 1, N'Администратор системы');

INSERT INTO DocumentLines (DocumentId, ProductId, Quantity, Price) VALUES
(1, 1, 10, 2100.00), (1, 2, 10, 1650.00), (1, 3, 5, 520.00),
(1, 4, 4, 280.00),  (1, 5, 20, 640.00),  (1, 6, 305, 18.00);
GO