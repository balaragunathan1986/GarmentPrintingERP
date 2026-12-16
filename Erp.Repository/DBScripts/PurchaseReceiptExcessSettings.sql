IF COL_LENGTH('dbo.GeneralSettings', 'PurchaseReceiptExcessPerQty') IS NULL
BEGIN
    ALTER TABLE [dbo].[GeneralSettings]
    ADD [PurchaseReceiptExcessPerQty] DECIMAL(5,2) NOT NULL
        CONSTRAINT [DF_GeneralSettings_PurchaseReceiptExcessPerQty] DEFAULT (0);
END;
GO

IF COL_LENGTH('dbo.GeneralSettings', 'PurchaseReceiptExcessQty') IS NULL
BEGIN
    ALTER TABLE [dbo].[GeneralSettings]
    ADD [PurchaseReceiptExcessQty] DECIMAL(18,2) NOT NULL
        CONSTRAINT [DF_GeneralSettings_PurchaseReceiptExcessQty] DEFAULT (0);
END;
GO
