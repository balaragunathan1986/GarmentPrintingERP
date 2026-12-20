# cshell-api
Coconut Shell charcoal manufacture and sales.

## Purchase print tracking

Before deploying, run `Erp.Repository\DBScripts\PurchasePrintAttempts.sql` against
the SQL Server database. The first recorded print attempt for an approved purchase
is Original; later attempts are Duplicate Copy across all users. Existing purchases
start at zero unless their print counts are populated separately. An attempt is
recorded before opening the print dialog, even if printing is cancelled or fails.

For purchase receipts, returns and invoices, job orders, inward, outward, finance
invoices and payments, run `Erp.Repository\DBScripts\DocumentPrintAttempts.sql`.
Their print attempts are shared across users. Existing local browser print history
cannot be migrated automatically; existing rows start at zero unless populated separately.

## Purchase approved rates

Before deploying, run `Erp.Repository\DBScripts\PurchaseApprovedRate.sql` against the
SQL Server database. Purchase approval saves the entered rate in nullable
`Purchase_Detail.AppRate` (`NUMERIC(15,2)`) without replacing the original `Rate`.
New purchase receipts and their stock entries use only `AppRate`. Purchases must
be approved and every received line must have an approved rate; missing approved
rates are rejected, not backfilled from `Rate`. Existing receipts retain their
saved rates. Existing approved purchases with null `AppRate` require rate review
and reapproval before creating further receipts.
Reverting approval resets all submitted purchase detail approved rates to zero;
the original purchase rates are retained.

## Quotation invoices

Before deploying the invoice/quotation conversion changes, run
`Erp.Repository\DBScripts\InvoiceQuotationConversion.sql` against the existing SQL Server database.
The script adds the master fields and permits invoice details without outward references.

Before deploying good-receipt invoices, ensure the purchase-receipt tables have been created by
`Erp.Repository\DBScripts\PurchaseReceipt.sql`, then run
`Erp.Repository\DBScripts\InvoicePurchaseReceipt.sql` against the database. The invoice detail
table gains nullable purchase-receipt references; good-receipt (`InvoiceType: "G"`) details are
saved with null `Outward_ID` and `OutwardDetail_Id`.

Use `Invoice_Source: "Quotation"` and a non-empty `Quotation_Id` when creating an invoice
from a quotation; manual invoices use `Invoice_Source: "Manual"` and a null `Quotation_Id`.
Quotation invoice details are saved with null `Outward_ID` and `OutwardDetail_Id`, regardless
of the values sent. For manual invoices, supplied outward IDs must exist, and when both are
supplied the detail must belong to the specified outward.
Only one invoice can be linked to a quotation. The source and quotation cannot be changed
after invoice creation. Deleting the invoice clears the quotation's conversion fields;
a converted quotation cannot be deleted while its invoice exists. Conversion fields in
quotation save requests are server-managed and are not used to change the link.

`Valid_Until` is calculated as the calendar date of `Quotation_Date` plus `Validity_Days`
(default 30). It is null when `Quotation_Date` is null; supplied `Valid_Until` values are
not used. Existing quotations receive the default number of days but their existing
`Valid_Until` remains null until saved.
