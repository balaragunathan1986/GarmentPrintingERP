IF COL_LENGTH('dbo.GeneralSettings', 'EnablePurchaseMail') IS NULL
BEGIN
    ALTER TABLE [dbo].[GeneralSettings] ADD [EnablePurchaseMail] BIT NOT NULL
        CONSTRAINT [DF_GeneralSettings_EnablePurchaseMail] DEFAULT (0);
END;
GO

IF COL_LENGTH('dbo.GeneralSettings', 'EnablePurchaseInvoiceMail') IS NULL
BEGIN
    ALTER TABLE [dbo].[GeneralSettings] ADD [EnablePurchaseInvoiceMail] BIT NOT NULL
        CONSTRAINT [DF_GeneralSettings_EnablePurchaseInvoiceMail] DEFAULT (0);
END;
GO

IF COL_LENGTH('dbo.GeneralSettings', 'EnableOutwardMail') IS NULL
BEGIN
    ALTER TABLE [dbo].[GeneralSettings] ADD [EnableOutwardMail] BIT NOT NULL
        CONSTRAINT [DF_GeneralSettings_EnableOutwardMail] DEFAULT (0);
END;
GO

IF COL_LENGTH('dbo.GeneralSettings', 'EnableInvoiceMail') IS NULL
BEGIN
    ALTER TABLE [dbo].[GeneralSettings] ADD [EnableInvoiceMail] BIT NOT NULL
        CONSTRAINT [DF_GeneralSettings_EnableInvoiceMail] DEFAULT (0);
END;
GO
