# DocFlow AI — Business Rules

## 1. Financial & Extraction Integrity
- All monetary quantities and amounts use `decimal` (`decimal(18,4)` for unit prices/quantities, `decimal(18,2)` for totals/taxes). Floating-point types (`float`/`double`) are forbidden for money.
- AI and OCR services must never invent missing values. Unconfident fields remain `null` with low confidence or uncertainty status.
- Manual corrections preserve original extracted values and create immutable `AuditLogs` entries.

## 2. Vietnamese Tax & Invoice Rules
- Vietnamese Tax Identification Number (Mã số thuế / MST): 10 digits (`NNNNNNNNNN`) or 13 digits (`NNNNNNNNNN-NNN` / `NNNNNNNNNNNNN`) with standard Mod-11 check digit validation on the first 10 digits.
- Vietnamese e-invoice XML (Thông tư 78/2021/TT-BTC / Nghị định 123/2020/NĐ-CP) is parsed deterministically from `<HDon>`, `<DLHDon>`, `<TTChung>`, `<NBan>`, `<NMua>`, `<DSHHDVu>`, `<TToan>`.

## 3. Financial Validation
- Line calculation: `LineSubtotal = Quantity * UnitPrice - DiscountAmount`.
- Line tax: `TaxAmount = TaxableBase * TaxRate / 100`.
- Document totals: `Sum(LineSubtotal) == Subtotal`, `Subtotal - DocumentDiscount == TaxableAmount`, `TaxableAmount + VatAmount + OtherTaxes + ShippingFee == TotalAmount`.
- Configurable rounding tolerance (default `1.00 VND` / `0.01 USD`).

## 4. Duplicate Detection
- Signals: File SHA-256 checksum, Supplier Tax ID + Invoice Number + Invoice Symbol, Issue Date + Total Amount, Text/Supplier similarity.
- Classifications: `ExactFileDuplicate`, `SameInvoiceDifferentFile`, `PotentialDuplicate`, `SimilarLegitimate`.
- Duplicates are flagged for human review; never automatically deleted.

## 5. Three-Way Matching
- Compares Purchase Order, Goods Receipt(s), and Supplier Invoice across supplier, item, quantity, unit price, tax, discount, total, currency, and delivery status.
- Mismatched invoices cannot be auto-approved unless an explicit tenant policy permits override with justification.

## 6. Tenant Isolation & State Transitions
- Every tenant-owned entity carries `TenantId`, filtered via EF Core global query filters AND validated explicitly in services.
- Document status transitions follow an explicit state machine; arbitrary frontend status jumps are rejected.
