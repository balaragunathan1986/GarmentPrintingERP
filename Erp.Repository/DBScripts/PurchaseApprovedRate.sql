IF COL_LENGTH('dbo.Purchase_Detail', 'AppRate') IS NULL
BEGIN
    ALTER TABLE [dbo].[Purchase_Detail]
    ADD [AppRate] NUMERIC(15, 2) NULL;
END;
GO
