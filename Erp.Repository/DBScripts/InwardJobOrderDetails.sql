IF COL_LENGTH('dbo.Inward_Item', 'JobOrder_Details_Id') IS NULL
BEGIN
    ALTER TABLE [dbo].[Inward_Item]
    ADD [JobOrder_Details_Id] UNIQUEIDENTIFIER NULL;
END;

IF COL_LENGTH('dbo.Inward_Item', 'BalJobQty') IS NULL
BEGIN
    ALTER TABLE [dbo].[Inward_Item]
    ADD [BalJobQty] DECIMAL(18,3) NULL;
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = 'FK_Inward_Item_joborder_details'
      AND parent_object_id = OBJECT_ID('dbo.Inward_Item')
)
BEGIN
    ALTER TABLE [dbo].[Inward_Item] WITH CHECK
    ADD CONSTRAINT [FK_Inward_Item_joborder_details]
        FOREIGN KEY ([JobOrder_Details_Id])
        REFERENCES [dbo].[JobOrder_Details] ([JobOrder_Details_Id]);
END;
