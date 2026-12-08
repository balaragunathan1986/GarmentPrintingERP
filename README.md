# cshell-api
Coconut Shell charcoal manufacture and sales.

## Internal memos

Before deploying, run `Erp.Repository\DBScripts\InternalMemo.sql` against the SQL Server
database. The script creates the tables if absent and adds a disabled Internal Memo menu
permission for existing roles. Enable that permission for the roles that need the menu.
The script does not migrate existing tables; verify their column names match the
script before deploying.
Memo numbers are assigned on save as `IM-<financial-year>-<five-digit sequence>`.
`GET api/v1/purchase/InternalMemo/generateNumber` previews the next number;
it does not reserve it, so the final number returned on save may differ.
Use `GET` and `POST` at `api/v1/purchase/InternalMemo`, and `GET`, `PUT`, and
`DELETE` at `api/v1/purchase/InternalMemo/{id}`. Create and update accept a
`master` object and a `details` array. Use the all-zero GUID
`00000000-0000-0000-0000-000000000000` (or omit the identifier) for a new
master or detail; preserve existing detail identifiers when updating. Optional
GUID fields must be null rather than empty strings. Omitted existing details
are removed, and deleting a memo is a soft delete.
Create and update require a reference number, `Unit_Or_Other` of `U` or `O`,
and at least one detail with item, UOM, color, size, and a positive quantity
with at most three decimal places. Item/color/size combinations must be unique
within a memo, even when the UOM differs.

## Internal memo returns

Run `Erp.Repository\DBScripts\InternalMemoReturn.sql` after `InternalMemo.sql`
and before deploying. It creates the return tables if absent; existing tables
must already match the script. The return menu uses the Internal Memo permission.

New returns must reference an internal memo for the selected supplier whose
Return flag is `Y`. Return items are selected from that memo, and their original
memo and detail identifiers are saved. Return quantities are entered by the
user and are not capped by the memo quantity. Existing independent returns
remain editable. A saved linked return keeps its supplier, memo and item
identities; referenced memo details cannot be deleted. Numbers are assigned on save as
`IMR-<financial-year>-<five-digit sequence>`; `GET
api/v1/purchase/InternalMemoReturn/generateNumber` only previews the next number.
The API supports `GET` and `POST` at `api/v1/purchase/InternalMemoReturn`,
and `GET` and `PUT` at `api/v1/purchase/InternalMemoReturn/{id}`. Create and
update accept `master` and `details`, using the same new and existing detail
identifier rules as internal memos. Supplier, reference number, unit/other,
and at least one item with UOM, color, size, and positive quantity (up to three
decimal places) are required. Duplicate item/color/size combinations are rejected.

## Quotation invoices

Before deploying the invoice/quotation conversion changes, run
`Erp.Repository\DBScripts\InvoiceQuotationConversion.sql` against the existing SQL Server database.
The script adds the master fields and permits invoice details without outward references.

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
