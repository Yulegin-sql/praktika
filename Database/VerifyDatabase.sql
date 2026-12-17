-- Выполнять после CreateDatabase.sql. Проверки не сохраняют изменения.
USE KultmostPractice;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @manager int=(SELECT UserID FROM dbo.Users WHERE Login=N'demo2');
DECLARE @admin int=(SELECT UserID FROM dbo.Users WHERE Login=N'demo3');
DECLARE @client int=(SELECT MIN(ClientID) FROM dbo.Clients);
DECLARE @a int, @b int, @p decimal(10,2);
SELECT @a=v.VariantID, @p=p.Price FROM dbo.Products p
JOIN dbo.ProductVariants v ON v.ProductID=p.ProductID JOIN dbo.Formats f ON f.FormatID=v.FormatID
WHERE p.ProductName=N'Репродукция «Тихий берег»' AND f.FormatName=N'А4';
SELECT @b=v.VariantID FROM dbo.Products p
JOIN dbo.ProductVariants v ON v.ProductID=p.ProductID JOIN dbo.Formats f ON f.FormatID=v.FormatID
WHERE p.ProductName=N'Репродукция «Тихий берег»' AND f.FormatName=N'А3';
DECLARE @oldA int=(SELECT Stock FROM dbo.ProductVariants WHERE VariantID=@a);
DECLARE @oldB int=(SELECT Stock FROM dbo.ProductVariants WHERE VariantID=@b);
IF @oldA IS NULL OR @oldB IS NULL OR @oldA<2 OR @oldB<1 OR @manager IS NULL OR @admin IS NULL OR @client IS NULL
    THROW 51001, N'Для проверки нужны демонстрационные позиции, роли и доступные остатки.', 1;

DECLARE @items dbo.OrderLineInput, @id int, @date datetime2(0)='2026-12-17T10:30:00';
INSERT @items VALUES (@a,2,@p),(@b,1,@p);
BEGIN TRY
    BEGIN TRANSACTION;
    EXEC dbo.SaveOrder @UserID=@manager,@ClientID=@client,@Items=@items,@OrderID=@id OUTPUT;
    IF @id IS NULL OR (SELECT COUNT(*) FROM dbo.OrderItems WHERE OrderID=@id)<>2
        THROW 51002, N'Заказ из двух строк не записан.', 1;
    IF (SELECT Stock FROM dbo.ProductVariants WHERE VariantID=@a)<>@oldA-2
       OR (SELECT Stock FROM dbo.ProductVariants WHERE VariantID=@b)<>@oldB-1
        THROW 51003, N'Неверное списание остатков.', 1;
    IF (SELECT SUM(Quantity*UnitPrice) FROM dbo.OrderItems WHERE OrderID=@id)<>@p*3
        THROW 51004, N'Неверная сумма после оформления.', 1;
    EXEC dbo.ChangeOrderDate @UserID=@admin,@OrderID=@id,@OrderDate=@date;
    IF (SELECT OrderDate FROM dbo.Orders WHERE OrderID=@id)<>@date
        THROW 51005, N'Дата не обновилась.', 1;
    EXEC dbo.RemoveOrderItem @UserID=@admin,@OrderID=@id,@VariantID=@b;
    IF (SELECT Stock FROM dbo.ProductVariants WHERE VariantID=@b)<>@oldB
       OR (SELECT SUM(Quantity*UnitPrice) FROM dbo.OrderItems WHERE OrderID=@id)<>@p*2
        THROW 51006, N'Удаление строки не пересчитало остаток и сумму.', 1;
    EXEC dbo.RemoveOrder @UserID=@manager,@OrderID=@id;
    IF EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderID=@id)
       OR EXISTS (SELECT 1 FROM dbo.OrderItems WHERE OrderID=@id)
       OR (SELECT Stock FROM dbo.ProductVariants WHERE VariantID=@a)<>@oldA
        THROW 51007, N'Удаление заказа не вернуло исходный остаток.', 1;
    ROLLBACK;
    SELECT N'Оформление, сумма, дата, удаление строки и заказа' AS Проверка, N'Пройдено' AS Результат;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;

DELETE @items;
INSERT @items VALUES (@a,1,@p),(@b,@oldB+1,@p);
DECLARE @orderCount int=(SELECT COUNT(*) FROM dbo.Orders);
BEGIN TRY
    EXEC dbo.SaveOrder @UserID=@manager,@ClientID=@client,@Items=@items,@OrderID=@id OUTPUT;
    THROW 51008, N'Заказ сверх остатка должен быть отклонён.', 1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER()<>50003 THROW;
    IF (SELECT Stock FROM dbo.ProductVariants WHERE VariantID=@a)<>@oldA
       OR (SELECT Stock FROM dbo.ProductVariants WHERE VariantID=@b)<>@oldB
       OR (SELECT COUNT(*) FROM dbo.Orders)<>@orderCount
        THROW 51009, N'После отказа данные изменились.', 1;
    SELECT N'Откат заказа при нехватке товара' AS Проверка, N'Пройдено' AS Результат;
END CATCH;
GO
