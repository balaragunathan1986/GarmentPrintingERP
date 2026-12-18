IF COL_LENGTH('dbo.Inward_Master', 'AmendmentReviewRequired') IS NULL
    ALTER TABLE dbo.Inward_Master ADD AmendmentReviewRequired bit NOT NULL
        CONSTRAINT DF_Inward_Master_AmendmentReviewRequired DEFAULT (0);
GO

IF COL_LENGTH('dbo.Inward_Master', 'AmendmentVersion') IS NULL
    ALTER TABLE dbo.Inward_Master ADD AmendmentVersion int NOT NULL
        CONSTRAINT DF_Inward_Master_AmendmentVersion DEFAULT (0);
GO
