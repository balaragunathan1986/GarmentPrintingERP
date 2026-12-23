CREATE TABLE [dbo].[GeneralSettings](
	[EnableCuttingPercentage] [bit] NULL,
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[ShowQuotationRemarks] [bit] NULL,
	[AmendQuantityBeforeOutward] [bit] NULL,
	[EnablePurchaseMail] BIT NOT NULL CONSTRAINT [DF_GeneralSettings_EnablePurchaseMail] DEFAULT (0),
	[EnablePurchaseInvoiceMail] BIT NOT NULL CONSTRAINT [DF_GeneralSettings_EnablePurchaseInvoiceMail] DEFAULT (0),
	[EnableOutwardMail] BIT NOT NULL CONSTRAINT [DF_GeneralSettings_EnableOutwardMail] DEFAULT (0),
	[EnableInvoiceMail] BIT NOT NULL CONSTRAINT [DF_GeneralSettings_EnableInvoiceMail] DEFAULT (0),
	[PurchaseReceiptExcessPerQty] DECIMAL(5,2) NOT NULL DEFAULT (0),
	[PurchaseReceiptExcessQty] DECIMAL(18,2) NOT NULL DEFAULT (0),
PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO

ALTER TABLE [dbo].[GeneralSettings] ADD DEFAULT ((0)) FOR [EnableCuttingPercentage]
GO
