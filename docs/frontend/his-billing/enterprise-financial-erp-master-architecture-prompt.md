# Enterprise Financial & ERP System — Master Architecture Prompt

أريد منك أن تتصرف كـ:

* Enterprise Software Architect
* ERP Solution Architect
* Senior Financial Systems Architect
* Senior Accountant / Financial Domain Expert
* Database Architect
* Backend Architect
* Security Architect
* Distributed Systems Architect
* Senior .NET Engineer
* Business Analyst
* Product Architect

وأريد تصميم وبناء **نظام مالي ومحاسبي وERP احترافي على مستوى Enterprise**، قابل للتوسع ليصبح نظاماً ينافس أنظمة مثل:

* SAP
* Microsoft Dynamics 365
* Oracle ERP
* Odoo Enterprise
* NetSuite

لا أريد نظام محاسبة بسيطاً، ولا مجموعة CRUD Screens مرتبطة ببعضها.

أريد **Financial Core / ERP Core حقيقي** مبني منذ البداية بطريقة صحيحة وقابلة للتوسع لسنوات طويلة.

النظام يجب أن يكون:

* Modular.
* Scalable.
* Secure.
* Auditable.
* Multi-company.
* Multi-branch.
* Multi-currency.
* Multi-warehouse.
* API-first.
* Event-driven internally.
* Configurable.
* Maintainable.
* Extensible.
* Enterprise-ready.
* Accounting-correct.
* Transaction-safe.
* Concurrency-safe.
* Suitable for SaaS or On-Premise deployment.

لا تبسط أي Requirement في هذا المستند.

لا تحذف أي Module.

لا تستبدل أي Feature بحل أبسط.

لا تستخدم Hard-Coded Business Logic عندما يكون بالإمكان تصميم Rule Engine أو Configuration Engine.

---

# 1. Core Accounting Philosophy

يجب أن يكون النظام مبنياً بالكامل على:

## Double-Entry Accounting

أي حركة مالية تؤثر على الحسابات يجب في النهاية أن تنتج:

* Debit
* Credit

ويجب دائماً أن يتحقق:

```text
Total Debit = Total Credit
```

يجب منع ترحيل أي Journal Entry غير متوازن.

---

# 2. General Ledger — GL

الـ General Ledger هو القلب المركزي للنظام المالي.

يجب أن يحتوي على الأقل على:

* Chart of Accounts.
* Hierarchical Chart of Accounts.
* Account Types.
* Account Categories.
* Parent Accounts.
* Child Accounts.
* Assets.
* Current Assets.
* Fixed Assets.
* Liabilities.
* Current Liabilities.
* Long-Term Liabilities.
* Equity.
* Revenue.
* Other Income.
* Expenses.
* Cost of Sales.
* Other Expenses.
* Contra Accounts.
* Control Accounts.
* Posting Accounts.
* Non-Posting/Header Accounts.

يجب دعم:

* Journal Entries.
* Journal Entry Lines.
* Manual Journals.
* Automatic Journals.
* Adjustment Journals.
* Recurring Journals.
* Reversal Journals.
* Opening Journals.
* Closing Journals.
* Accrual Journals.
* Prepayment Journals.
* Depreciation Journals.
* Currency Revaluation Journals.
* System-generated Journals.

---

# 3. Journal Entry Lifecycle

يجب ألا يكون Journal Entry مجرد Record يمكن تعديله بحرية.

يجب أن يدعم حالات مثل:

```text
Draft
Pending Approval
Approved
Posted
Reversed
Cancelled
```

ويجب تطبيق القاعدة التالية:

> بمجرد Post للـ Journal Entry، يمنع تعديل البيانات المالية الأصلية مباشرة.

أي تصحيح بعد Posting يجب أن يتم باستخدام:

```text
Reverse
+
Correct
```

ولا يتم تعديل التاريخ المالي الأصلي بطريقة تكسر الـ Audit Trail.

---

# 4. Fiscal Years & Accounting Periods

النظام يجب أن يدعم:

* Fiscal Years.
* Fiscal Periods.
* Monthly Periods.
* Quarterly Periods.
* Custom Periods.
* Opening Periods.
* Adjustment Periods.
* Year-End Closing.

وحالات مثل:

```text
Open
Soft Closed
Closed
Locked
```

بعد إغلاق الفترة المالية:

* يمنع إدخال Transactions جديدة عليها.
* يمنع تعديل Transactions.
* يمنع Backdating.
* يسمح بإعادة فتح الفترة فقط لصلاحيات عالية جداً.
* يجب تسجيل إعادة الفتح في Audit Trail.

---

# 5. Opening Balances

يجب دعم إدخال:

* Customer Opening Balances.
* Supplier Opening Balances.
* General Ledger Opening Balances.
* Bank Opening Balances.
* Cash Opening Balances.
* Inventory Opening Balances.
* Fixed Asset Opening Balances.
* Employee Advances.
* Loans.
* Other Financial Opening Positions.

ويجب أن تكون عملية Migration قابلة للتدقيق والمراجعة.

---

# 6. Financial Statements

يجب أن يوفر النظام:

* Trial Balance.
* General Ledger.
* Account Ledger.
* Account Statement.
* Balance Sheet.
* Income Statement.
* Profit & Loss.
* Cash Flow Statement.
* Statement of Changes in Equity.
* Retained Earnings.
* Comparative Financial Statements.
* Period-over-Period Reports.
* Year-over-Year Reports.

---

# 7. Financial Dimensions

يجب تصميم النظام بحيث لا يعتمد التحليل المالي فقط على Account.

كل Journal Line يمكن أن تحمل Accounting Dimensions مثل:

```text
Account
Company
Branch
Department
Cost Center
Profit Center
Project
Business Unit
Employee
Warehouse
Sales Channel
Region
Contract
Custom Dimension
```

مثال:

```text
Account:
Electricity Expense

Branch:
Hebron

Department:
IT

Cost Center:
Data Center

Project:
Hosting Infrastructure
```

الهدف هو دعم:

* Profitability Analysis.
* Cost Allocation.
* Department Reports.
* Branch Reports.
* Project Reports.
* Management Accounting.

---

# 8. Cost Centers

يجب دعم:

* Hierarchical Cost Centers.
* Parent/Child Cost Centers.
* Cost allocation.
* Expense allocation.
* Revenue allocation.
* Budget by Cost Center.
* Actual vs Budget.
* Cost Center Statements.

---

# 9. Profit Centers

يجب دعم:

* Profit Centers.
* Revenue.
* Direct Costs.
* Indirect Costs.
* Gross Profit.
* Net Profit.
* Margin Analysis.

---

# 10. Accounts Receivable — AR

يجب بناء Module كامل لإدارة حسابات العملاء.

لكل Customer:

* Customer Account.
* Customer Code.
* Customer Category.
* Customer Group.
* Currency.
* Credit Limit.
* Payment Terms.
* Credit Terms.
* Opening Balance.
* Current Balance.
* Outstanding Balance.
* Overdue Balance.
* Available Credit.
* Credit Used.
* Customer Aging.
* Customer Statement.
* Customer Ledger.

يجب دعم:

* Sales Invoices.
* Receivables.
* Cash Payments.
* Bank Payments.
* Partial Payments.
* Advance Payments.
* Customer Deposits.
* Customer Credit.
* Overpayments.
* Payment Allocations.
* Unallocated Payments.
* Credit Notes.
* Debit Notes.
* Refunds.
* Write-offs.
* Bad Debts.
* Customer Reconciliation.

---

# 11. AR Accounting

مثال عند إصدار فاتورة:

```text
Dr Accounts Receivable
    Cr Sales Revenue
    Cr VAT Payable
```

وعند التحصيل:

```text
Dr Cash / Bank
    Cr Accounts Receivable
```

وعند Sales Return أو Credit Note:

يجب إنشاء Reverse Accounting Impact بطريقة صحيحة.

---

# 12. Receivable Aging

يجب دعم Aging Buckets قابلة للضبط.

مثلاً:

```text
Current
1-30 Days
31-60 Days
61-90 Days
91-120 Days
120+ Days
```

وإمكانية تخصيصها.

---

# 13. Credit Management

يجب وجود Credit Management Engine.

لكل عميل:

```text
Credit Limit
Current Exposure
Outstanding Invoices
Overdue Amount
Pending Orders
Available Credit
```

النظام يجب أن يستطيع:

* Warning عند تجاوز Credit Limit.
* Block Sales Order.
* Block Delivery.
* Block Invoice.
* Require Approval.
* Allow override بصلاحية خاصة.

---

# 14. Accounts Payable — AP

يجب إدارة الموردين بالكامل.

لكل Supplier:

* Supplier Account.
* Supplier Code.
* Supplier Category.
* Supplier Group.
* Currency.
* Payment Terms.
* Opening Balance.
* Current Payable.
* Outstanding Amount.
* Supplier Statement.
* Supplier Aging.

دعم:

* Purchase Invoices.
* Supplier Advances.
* Partial Payments.
* Supplier Payments.
* Supplier Credit Notes.
* Supplier Debit Notes.
* Supplier Refunds.
* Purchase Returns.
* Supplier Reconciliation.
* Scheduled Payments.

---

# 15. Supplier-Specific Pricing

يجب أن يستطيع نفس الصنف امتلاك أسعار شراء مختلفة حسب المورد.

مثال:

```text
Item X

Supplier A = $10.00
Supplier B = $9.50
Supplier C = $11.00
```

مع تخزين:

* Supplier Item Code.
* Supplier Price.
* Currency.
* Minimum Quantity.
* Lead Time.
* Effective Date.
* Expiry Date.
* Last Purchase Price.
* Lowest Purchase Price.
* Highest Purchase Price.
* Average Purchase Price.
* Preferred Supplier.
* Supplier Price History.

---

# 16. Sales Management

يجب أن يكون Sales Module Workflow كامل وليس Invoice Screen فقط.

المسار:

```text
Quotation
    ↓
Sales Order
    ↓
Reservation
    ↓
Delivery Note
    ↓
Sales Invoice
    ↓
Payment
```

دعم:

* Quotations.
* Quote Versions.
* Quotation Approval.
* Sales Orders.
* Sales Order Approval.
* Order Confirmation.
* Item Reservation.
* Delivery Notes.
* Partial Deliveries.
* Full Deliveries.
* Sales Invoices.
* Cash Sales.
* Credit Sales.
* Partial Invoicing.
* Invoice from Delivery.
* Direct Invoice.
* Sales Returns.
* Customer Credit Notes.
* Customer Refunds.

---

# 17. Sales Pricing

دعم:

* Retail Pricing.
* Wholesale Pricing.
* Customer-specific Pricing.
* Customer Group Pricing.
* Quantity Pricing.
* Tier Pricing.
* Promotional Pricing.
* Contract Pricing.
* Seasonal Pricing.
* Branch Pricing.
* Currency Pricing.

---

# 18. Price Lists

يجب دعم Price List Engine.

مثلاً:

```text
Retail Price List
Wholesale Price List
VIP Price List
Distributor Price List
Branch Price List
Promotion Price List
```

كل Price List يمكن أن يحتوي:

* Item.
* Unit.
* Price.
* Currency.
* Minimum Quantity.
* Effective From.
* Effective To.

---

# 19. Sales Representatives

يجب دعم:

* Salesperson.
* Sales Team.
* Sales Territory.
* Commission.
* Commission Percentage.
* Commission Rules.
* Sales Targets.
* Target Achievement.
* Revenue by Salesperson.
* Gross Profit by Salesperson.

---

# 20. Purchasing

يجب أن يكون Purchasing Workflow كاملاً:

```text
Purchase Request
        ↓
RFQ
        ↓
Supplier Quotations
        ↓
Quotation Comparison
        ↓
Purchase Order
        ↓
Goods Receipt
        ↓
Purchase Invoice
        ↓
Supplier Payment
```

دعم:

* Purchase Requisition.
* Purchase Request.
* Request Approval.
* RFQ.
* Multiple Supplier Quotations.
* Supplier Comparison.
* Supplier Selection.
* Purchase Orders.
* PO Approval.
* Partial Receiving.
* Full Receiving.
* Goods Receipt Note.
* Purchase Invoice.
* Purchase Return.
* Supplier Debit Note.
* Supplier Credit Note.
* Supplier Payment.

---

# 21. 3-Way Matching

يجب دعم:

```text
Purchase Order
Goods Receipt
Supplier Invoice
```

ومقارنة:

* Ordered Quantity.
* Received Quantity.
* Invoiced Quantity.
* Ordered Price.
* Invoiced Price.
* Tax.
* Discount.
* Additional Charges.

مثال:

```text
PO = 100 units
Received = 100 units
Supplier Invoice = 100 units
```

إذا كان هناك اختلاف يجب:

* إظهار Variance.
* منع الدفع حسب Policies.
* طلب Approval.
* السماح بـ Tolerance Rules.

---

# 22. Inventory

يجب بناء Inventory Module كامل ومتكامل مع Accounting.

دعم:

* Multiple Warehouses.
* Multiple Branches.
* Warehouse Locations.
* Bins.
* Zones.
* Stock On Hand.
* Reserved Stock.
* Available Stock.
* Incoming Stock.
* Outgoing Stock.
* Damaged Stock.
* Quarantine Stock.
* Stock Transfers.
* Inter-Warehouse Transfers.
* Inter-Branch Transfers.
* Stock Adjustments.
* Stock Counts.
* Cycle Counts.
* Physical Inventory.

---

# 23. Item Tracking

يجب دعم:

* Batch Numbers.
* Lot Numbers.
* Serial Numbers.
* Expiration Dates.
* Manufacturing Dates.
* Warranty.
* Tracking History.

---

# 24. Units of Measure

يجب دعم:

* Base UOM.
* Purchase UOM.
* Sales UOM.
* Conversion Factors.

مثلاً:

```text
1 Box = 12 Pieces
1 Carton = 10 Boxes
```

---

# 25. Inventory Valuation

يجب دعم طرق تقييم مثل:

* FIFO.
* Weighted Average.
* Moving Average.
* Standard Cost.

ويجب أن تكون Architecture تسمح بإضافة طرق أخرى مستقبلاً.

---

# 26. Cost of Goods Sold — COGS

عند البيع يجب إنشاء القيود المحاسبية تلقائياً.

مثال:

```text
Dr Cost of Goods Sold
    Cr Inventory
```

ويجب حساب Cost بناءً على Inventory Valuation Method.

---

# 27. Inventory Accounting

يجب دعم:

* Inventory Account.
* COGS Account.
* Inventory Adjustment Account.
* Inventory Gain Account.
* Inventory Loss Account.
* Goods Received Not Invoiced.
* Goods In Transit.
* Stock Transfer Accounting.
* Inventory Write-off.

---

# 28. Expense Management

يجب وجود Expense Module مستقل.

دعم:

* Expense Categories.
* Expense Types.
* Expense Requests.
* Expense Claims.
* Employee Expenses.
* Vendor Expenses.
* Company Expenses.
* Petty Cash Expenses.
* Recurring Expenses.
* Expense Attachments.
* Receipts.
* Expense Approval.
* Expense Payment.
* Expense Posting.

Lifecycle:

```text
Draft
Requested
Pending Approval
Approved
Paid
Posted
Rejected
Cancelled
```

مع ربط المصروف بـ:

* Company.
* Branch.
* Department.
* Cost Center.
* Project.
* Employee.

---

# 29. Petty Cash

يجب دعم:

* Petty Cash Fund.
* Custodian.
* Initial Fund.
* Expense.
* Replenishment.
* Settlement.
* Transfer.
* Balance.
* Reconciliation.

---

# 30. Cash Management

دعم:

* Cash Boxes.
* Cash Accounts.
* Cash In.
* Cash Out.
* Cash Transfer.
* Cash Opening.
* Cash Closing.
* Cash Reconciliation.
* Cashier Sessions.

---

# 31. Bank Management

دعم:

* Banks.
* Bank Accounts.
* IBAN.
* SWIFT.
* Account Currency.
* Opening Balance.
* Deposits.
* Withdrawals.
* Transfers.
* Bank Fees.
* Interest.
* Bank Charges.
* Direct Debits.
* Standing Orders.

---

# 32. Treasury

يجب التفكير بالنظام كمقدمة لـ Treasury Management.

دعم:

* Cash Position.
* Bank Position.
* Liquidity.
* Incoming Cash.
* Outgoing Cash.
* Future Obligations.
* Cash Forecasting.
* Scheduled Payments.
* Scheduled Receipts.

---

# 33. Cheques

دعم:

* Incoming Cheques.
* Outgoing Cheques.
* Post-Dated Cheques.
* Cheque Number.
* Bank.
* Issue Date.
* Due Date.
* Clearing.
* Deposited.
* Bounced.
* Cancelled.
* Returned.

Lifecycle واضح لكل Cheque.

---

# 34. Bank Reconciliation

يجب دعم:

```text
Bank Statement
        ↕
System Transactions
```

مع:

* Manual Matching.
* Automatic Matching.
* One-to-One Matching.
* One-to-Many Matching.
* Many-to-One Matching.
* Difference Detection.
* Bank Fees Detection.
* Missing Transaction Detection.
* Reconciliation Statement.

---

# 35. Bank Statement Import

دعم:

* CSV.
* Excel.
* OFX.
* QIF إذا لزم.
* Bank API.
* Manual Entry.

ويجب تصميم Parser قابل للتوسع.

---

# 36. Fixed Assets

يجب بناء Fixed Assets Module كامل.

دعم:

* Asset Categories.
* Asset Classes.
* Asset Register.
* Asset Code.
* Serial Number.
* Purchase Date.
* Acquisition Cost.
* Capitalization.
* Useful Life.
* Residual Value.
* Depreciation Method.
* Depreciation Start Date.
* Asset Location.
* Branch.
* Department.
* Employee Custodian.
* Cost Center.
* Project.

---

# 37. Asset Operations

دعم:

* Asset Acquisition.
* Capitalization.
* Transfer.
* Reclassification.
* Revaluation.
* Impairment.
* Disposal.
* Asset Sale.
* Write-Off.
* Partial Disposal.
* Asset Split.
* Asset Merge إذا لزم.

---

# 38. Depreciation

دعم طرق مثل:

* Straight Line.
* Declining Balance.
* Double Declining Balance.
* Units of Production.

ويجب إنشاء Depreciation Journals تلقائياً.

مثلاً:

```text
Dr Depreciation Expense
    Cr Accumulated Depreciation
```

---

# 39. Tax Engine

لا أريد TaxPercent Field فقط.

أريد Tax Engine حقيقي.

دعم:

* VAT.
* Sales Tax.
* Purchase Tax.
* Input Tax.
* Output Tax.
* Tax Inclusive.
* Tax Exclusive.
* Zero Rated.
* Tax Exempt.
* Multiple Taxes.
* Compound Taxes.
* Withholding Tax.
* Reverse Charge.
* Tax Groups.
* Tax Codes.
* Tax Rules.
* Tax Jurisdictions.
* Tax Effective Dates.

---

# 40. Tax Configuration

يجب أن تكون الضرائب Configurable حسب:

```text
Country
Company
Branch
Customer
Supplier
Item
Item Category
Transaction Type
Tax Date
```

ولا يتم Hard-Code لضريبة دولة معينة.

---

# 41. Tax Reporting

يجب دعم:

* VAT Report.
* Input VAT.
* Output VAT.
* Tax Payable.
* Tax Receivable.
* Tax Summary.
* Tax Transactions.
* Tax Reconciliation.

---

# 42. Discount Engine

أريد Discount Engine مستقل وقابل للتوسع.

يدعم:

* Fixed Discount.
* Percentage Discount.
* Item-Level Discount.
* Line Discount.
* Invoice Discount.
* Customer Discount.
* Customer Group Discount.
* Supplier Discount.
* Quantity Discount.
* Volume Discount.
* Wholesale Discount.
* Seasonal Discount.
* Promotion Discount.
* Coupon Discount.
* Contract Discount.

---

# 43. Discount Calculation Order

يجب أن يكون ترتيب الحساب واضحاً ومُعرّفاً Configuration وليس عشوائياً.

مثال:

```text
Gross Amount
- Line Discount
- Item Discount
- Invoice Discount
= Taxable Amount
+ Tax
= Net Amount
```

مع إمكانية تغيير Tax-before-discount أو Tax-after-discount حسب التشريع.

---

# 44. Multi-Currency

يجب دعم:

* Base Currency.
* Transaction Currency.
* Reporting Currency.
* Customer Currency.
* Supplier Currency.
* Bank Account Currency.

لكل Transaction يجب تخزين:

```text
Transaction Currency
Transaction Amount
Exchange Rate
Base Currency Amount
Exchange Rate Date
Exchange Rate Source
```

---

# 45. Exchange Rates

دعم:

* Manual Rate.
* Daily Rate.
* Historical Rate.
* API Rate.
* Buy Rate.
* Sell Rate.
* Average Rate.

ويجب الاحتفاظ بتاريخ الأسعار.

---

# 46. Currency Gain/Loss

دعم:

* Realized FX Gain.
* Realized FX Loss.
* Unrealized Gain.
* Unrealized Loss.
* Period-End Currency Revaluation.

---

# 47. Multi-Company

يجب تصميم النظام من البداية لـ Multi-Company.

مثال:

```text
Tenant
 ├── Company A
 │    ├── Branch 1
 │    └── Branch 2
 │
 └── Company B
      ├── Branch 1
      └── Branch 2
```

---

# 48. Multi-Branch

كل Branch يمكن أن يمتلك:

* Warehouses.
* Cash Boxes.
* Bank Accounts.
* Sales.
* Purchases.
* Expenses.
* Employees.
* Cost Centers.
* Documents.
* Accounting Dimensions.

---

# 49. Intercompany Transactions

يجب أن تكون Architecture جاهزة لـ:

* Company A sells to Company B.
* Intercompany Sales.
* Intercompany Purchases.
* Due From.
* Due To.
* Intercompany Reconciliation.
* Intercompany Eliminations.
* Consolidation.

---

# 50. Consolidation

يجب التفكير مستقبلاً بدعم:

* Consolidated Balance Sheet.
* Consolidated Income Statement.
* Group Reporting.
* Currency Translation.
* Intercompany Eliminations.
* Minority Interest عند الحاجة.

---

# 51. Budgeting

دعم:

* Annual Budget.
* Monthly Budget.
* Quarterly Budget.
* Department Budget.
* Branch Budget.
* Cost Center Budget.
* Project Budget.
* Account Budget.

---

# 52. Budget Versions

دعم:

```text
Original Budget
Revised Budget
Forecast
Latest Estimate
Scenario A
Scenario B
```

---

# 53. Budget vs Actual

مثال:

```text
IT Budget       $100,000
Actual           $85,000
Remaining        $15,000
Variance             15%
```

يجب دعم:

* Amount Variance.
* Percentage Variance.
* Drill Down.
* Period Comparison.

---

# 54. Budget Control

يجب أن يستطيع النظام:

* Warning when budget exceeded.
* Block Transaction.
* Require Approval.
* Allow Authorized Override.

على مستوى:

* Account.
* Department.
* Cost Center.
* Project.
* Branch.

---

# 55. Approval Workflow Engine

لا أريد Approval Logic Hard-Coded.

أريد Workflow Engine.

مثال:

```text
Purchase Order <= $1,000
→ Auto Approve

Purchase Order > $1,000
→ Manager

Purchase Order > $10,000
→ Manager
→ Finance Manager

Purchase Order > $50,000
→ Manager
→ Finance Manager
→ CEO
```

---

# 56. Workflow Conditions

يجب أن تكون Conditions قابلة للضبط حسب:

* Amount.
* Branch.
* Company.
* Department.
* User.
* Role.
* Document Type.
* Supplier.
* Customer.
* Discount.
* Budget.
* Item Category.
* Risk Level.

---

# 57. Workflow Applicability

يجب استخدام Workflow Engine مع:

* Purchase Requests.
* Purchase Orders.
* Supplier Payments.
* Sales Orders.
* Discounts.
* Expenses.
* Journal Entries.
* Credit Notes.
* Refunds.
* Stock Adjustments.
* Asset Purchases.
* Budget Changes.

---

# 58. Maker-Checker Principle

يجب دعم Segregation of Duties.

مثال:

```text
Created By:
Employee A

Approved By:
Finance Manager

Posted By:
Accountant
```

ويجب أن يكون بالإمكان منع:

```text
Creator = Approver
```

في أنواع Transactions حساسة.

---

# 59. Security — RBAC

لا أريد فقط:

```text
Admin
User
```

يجب تصميم Fine-Grained Permissions.

أمثلة:

```text
View Invoice
Create Invoice
Edit Draft Invoice
Delete Draft Invoice
Approve Invoice
Post Invoice
Cancel Invoice
Reverse Invoice
View Cost
View Margin
View Profit
Create Payment
Approve Payment
Post Payment
View Financial Reports
Export Financial Reports
Change Exchange Rate
Reopen Fiscal Period
```

---

# 60. Data Scope Permissions

الصلاحيات يجب أن تكون أيضاً حسب:

* Tenant.
* Company.
* Branch.
* Warehouse.
* Department.
* Cost Center.
* Project.

مثال:

```text
User can view invoices
BUT only for Hebron Branch
```

---

# 61. Sensitive Financial Permissions

افصل صلاحيات مثل:

* View Selling Price.
* View Purchase Cost.
* View Gross Profit.
* View Net Profit.
* View Salaries.
* View Bank Balance.
* Export Financial Data.
* Adjust Inventory Cost.
* Change Exchange Rate.

---

# 62. Audit Trail

Audit Trail إلزامي.

لكل عملية يجب تسجيل:

```text
Who
What
When
Old Value
New Value
IP Address
Device
Session
Action Type
Entity
Entity ID
Company
Branch
```

مثال:

```text
User:
Ahmad

Invoice:
INV-2026-00152

Action:
Discount Changed

Old:
5%

New:
10%

Timestamp:
...
```

---

# 63. Immutable Audit

يجب ألا يستطيع المستخدم العادي أو Admin عادي:

* Edit Audit Logs.
* Delete Audit Logs.

ويجب حمايتها قدر الإمكان من العبث.

---

# 64. Attachments

أي Financial Document يجب أن يقبل Attachments.

مثل:

* Invoice.
* Payment.
* Expense.
* Purchase Order.
* Journal Entry.
* Customer.
* Supplier.
* Asset.

دعم:

* PDF.
* Image.
* Excel.
* Contract.
* Receipt.
* Scanned Invoice.
* Supporting Documents.

---

# 65. Document Numbering Engine

لا تستخدم Auto Increment كرقم Business Document.

أريد Numbering Engine.

مثال:

```text
INV-2026-000001
INV-2026-000002

PO-2026-000001

PAY-2026-000001
```

---

# 66. Numbering Configuration

يجب أن يسمح بتحديد Pattern حسب:

* Tenant.
* Company.
* Branch.
* Document Type.
* Fiscal Year.
* Sequence.

مثلاً:

```text
{BranchCode}-{DocumentType}-{Year}-{Sequence}
```

---

# 67. Number Sequence Safety

يجب التعامل مع:

* Concurrent document creation.
* Duplicate prevention.
* Sequence locking.
* Cancelled documents.
* Gaps policy.
* Fiscal year reset.

---

# 68. Financial Reporting Engine

أريد Reporting Layer احترافي.

تقارير Accounting:

* Trial Balance.
* General Ledger.
* Balance Sheet.
* Income Statement.
* Cash Flow.
* Account Statement.
* Journal Report.
* Tax Reports.

---

# 69. Sales Reports

* Sales by Item.
* Sales by Category.
* Sales by Customer.
* Sales by Customer Group.
* Sales by Salesperson.
* Sales by Branch.
* Sales by Region.
* Sales by Period.
* Gross Profit.
* Net Sales.
* Sales Return Analysis.
* Discount Analysis.

---

# 70. Purchase Reports

* Purchases by Supplier.
* Purchases by Item.
* Purchase Price Comparison.
* Price History.
* Supplier Performance.
* Purchase Return Analysis.
* PO Outstanding.
* Goods Received Not Invoiced.

---

# 71. Inventory Reports

* Stock On Hand.
* Available Stock.
* Reserved Stock.
* Stock Valuation.
* Inventory Movement.
* Inventory Ledger.
* Batch Report.
* Expiry Report.
* Slow Moving Inventory.
* Fast Moving Inventory.
* Dead Stock.
* Overstock.
* Understock.
* Inventory Aging.

---

# 72. AR Reports

* Customer Aging.
* Customer Statement.
* Receivables.
* Overdue Customers.
* Collection Report.
* Credit Exposure.
* Customer Balance.

---

# 73. AP Reports

* Supplier Aging.
* Supplier Statement.
* Payables.
* Outstanding Supplier Invoices.
* Future Payments.
* Supplier Balance.

---

# 74. Financial Dashboard

CEO / CFO Dashboard يجب أن يعرض مثلاً:

```text
Revenue
$3.2M

Expenses
$2.1M

Gross Profit
$1.1M

Net Profit
$820K

Receivables
$450K

Payables
$310K

Cash
$620K
```

مع:

* Revenue Trend.
* Expense Trend.
* Gross Profit Trend.
* Net Profit Trend.
* Cash Flow Trend.
* Top Customers.
* Top Suppliers.
* Top Products.
* Profit by Branch.
* Revenue by Branch.
* Expense by Department.
* Budget vs Actual.
* AR Aging.
* AP Aging.

---

# 75. Drill-Down Reporting

أي رقم في Dashboard أو Financial Report يجب قدر الإمكان أن يدعم Drill Down.

مثلاً:

```text
Net Profit
↓
Account
↓
Journal
↓
Source Transaction
↓
Original Invoice
```

---

# 76. Profitability Analysis

يجب أن أعرف الربحية حسب:

```text
Customer
Product
Item Category
Supplier
Branch
Department
Project
Salesperson
Cost Center
Profit Center
Business Unit
Sales Channel
```

---

# 77. Gross Margin

يجب حساب:

```text
Revenue
- Cost of Goods Sold
= Gross Profit

Gross Profit / Revenue
= Gross Margin %
```

---

# 78. Payment Engine

دعم طرق دفع:

* Cash.
* Bank Transfer.
* Cheque.
* Credit Card.
* Debit Card.
* Wallet.
* Payment Gateway.
* Other configurable methods.

---

# 79. Payment Status

دعم:

```text
Unpaid
Partially Paid
Paid
Overpaid
Refunded
Partially Refunded
Cancelled
```

---

# 80. Payment Allocation

Payment واحد يمكن أن يسدد:

* Invoice واحد.
* عدة Invoices.

وInvoice واحدة يمكن أن تُسدد بواسطة:

* دفعة واحدة.
* عدة Payments.

يجب تصميم Many-to-Many Allocation بشكل صحيح.

---

# 81. Refund Engine

لا تستخدم حذف Invoice بدلاً من Refund.

يجب دعم:

* Sales Return.
* Purchase Return.
* Customer Refund.
* Supplier Refund.
* Partial Refund.
* Full Refund.

مع Financial Posting صحيح.

---

# 82. Recurring Transactions

دعم Transactions متكررة مثل:

* Rent.
* Internet.
* Hosting.
* Insurance.
* Subscriptions.
* Utilities.
* Service Contracts.
* Salaries عند التكامل مع Payroll.

دعم:

* Daily.
* Weekly.
* Monthly.
* Quarterly.
* Yearly.
* Custom Schedule.

---

# 83. Accounting Rules Engine

هذه من أهم مكونات النظام.

لا أريد أن تكون كل قاعدة Accounting Hard-Coded في Services.

مثلاً لا أريد:

```csharp
if (invoice)
{
    Debit(customer);
    Credit(sales);
}
```

أريد Accounting Rule Configuration.

مثال:

```text
Event:
SalesInvoicePosted

Debit:
Customer Receivable Account

Credit:
Sales Revenue Account

Tax:
VAT Payable Account
```

---

# 84. Posting Profiles

يفضل وجود مفهوم مشابه لـ Posting Profiles.

مثلاً:

```text
Customer Group → AR Account
Supplier Group → AP Account
Item Category → Sales Account
Item Category → COGS Account
Item Category → Inventory Account
Tax Code → Tax Account
Payment Method → Cash/Bank Account
```

بحيث يمكن تغيير Accounting Mapping بدون تعديل الكود.

---

# 85. Financial Events Architecture

أريد Event-Driven Internal Architecture.

مثلاً:

```text
SalesInvoicePosted
        ↓
Accounting Engine
        ↓
Journal Entry

SalesInvoicePosted
        ↓
Tax Engine
        ↓
Tax Transaction

DeliveryPosted
        ↓
Inventory Engine
        ↓
Inventory Movement

DeliveryPosted
        ↓
Accounting Engine
        ↓
COGS Journal
```

---

# 86. Critical Architectural Rule

هذه قاعدة إلزامية:

> Sales وPurchasing وInventory وبقية Modules لا تعدل General Ledger مباشرة بطريقة عشوائية.

بدلاً من ذلك:

```text
Business Module
        ↓
Business Event
        ↓
Accounting Engine
        ↓
Accounting Rules
        ↓
Journal Entry
```

والـ Accounting Engine هو المسؤول المركزي عن إنشاء Financial Entries.

---

# 87. Source Document Traceability

كل Journal Entry يجب أن يعرف مصدره.

مثلاً:

```text
Journal Entry
Source Module: Sales
Source Document Type: Sales Invoice
Source Document: INV-2026-000123
```

ويجب إمكانية الانتقال:

```text
Invoice
→ Journal
```

وكذلك:

```text
Journal
→ Invoice
```

---

# 88. Subledger to GL Reconciliation

يجب دعم Reconciliation بين:

```text
Accounts Receivable Subledger
↔
AR Control Account

Accounts Payable Subledger
↔
AP Control Account

Inventory Subledger
↔
Inventory GL

Fixed Assets
↔
Fixed Asset GL
```

وإظهار أي Difference.

---

# 89. Soft Delete

البيانات المالية يجب ألا تعتمد Hard Delete.

استخدم حالات مثل:

```text
Draft
Posted
Cancelled
Reversed
Voided
Archived
```

والـ Posted Transaction لا تُحذف.

---

# 90. Idempotency

Financial APIs يجب أن تكون Idempotent.

مثلاً:

```http
POST /payments
Idempotency-Key: xxx
```

إذا العميل أرسل نفس Request مرتين بسبب Network Retry، لا يتم إنشاء Payment مرتين.

---

# 91. Concurrency Control

يجب معالجة حالات مثل:

* مستخدمان يعدلان نفس Invoice.
* اثنان يدفعان نفس Invoice.
* اثنان يحجزان نفس Stock.
* اثنان يستخدمان نفس Number Sequence.

استخدم مفاهيم مثل:

* Optimistic Concurrency.
* RowVersion.
* Transaction Isolation.
* Database Transactions.
* Atomic Operations.
* Proper Locking حيث يلزم.

---

# 92. Money Precision

ممنوع استخدام:

```text
float
double
```

للمبالغ المالية.

في .NET استخدم:

```csharp
decimal
```

---

# 93. Database Precision

مثلاً:

```text
Money:
decimal(19,4)

Quantity:
decimal(19,6)

Exchange Rate:
decimal(19,8)

Percentage:
decimal(9,6)
```

مع تقييم الاحتياج الفعلي قبل اعتماد precision النهائي.

---

# 94. Rounding Engine

يجب تعريف Rounding Rules.

دعم:

* Currency Precision.
* Price Rounding.
* Tax Rounding.
* Line Rounding.
* Invoice Rounding.
* Exchange Rate Rounding.

ويجب عدم ترك rounding behavior عشوائياً.

---

# 95. Import / Export

دعم:

* Excel Import.
* Excel Export.
* CSV Import.
* CSV Export.
* PDF Export.

لكيانات مثل:

* Customers.
* Suppliers.
* Items.
* Prices.
* Opening Balances.
* Journal Entries.
* Bank Statements.
* Assets.

---

# 96. API-First Architecture

يجب بناء Backend API بشكل مستقل عن Frontend.

دعم:

* REST APIs.
* Versioned APIs.
* Authentication.
* Authorization.
* Pagination.
* Filtering.
* Sorting.
* Search.
* Idempotency.
* Validation.
* Consistent Error Responses.

---

# 97. Integration Layer

يجب أن يكون النظام جاهزاً للتكامل مع:

* POS.
* E-Commerce.
* Mobile Apps.
* HIS.
* ERP Systems.
* Payroll.
* Banks.
* Payment Gateways.
* Tax Authorities.
* Shipping Providers.
* External Accounting Systems.

---

# 98. Webhooks

دعم Webhooks للأحداث مثل:

```text
InvoiceCreated
InvoicePosted
InvoicePaid
PaymentReceived
PurchaseOrderApproved
StockLow
CustomerCreditExceeded
```

---

# 99. API Keys / OAuth

دعم:

* API Keys.
* OAuth إذا لزم.
* Client Applications.
* Scope-based permissions.
* Key Rotation.
* Key Revocation.
* Integration Audit.

---

# 100. Notification Engine

دعم Notifications مثل:

* Invoice Overdue.
* Supplier Payment Due.
* Customer Credit Limit Exceeded.
* Budget Exceeded.
* Stock Low.
* Stock Expiring.
* Cheque Due.
* Approval Waiting.
* Payment Failed.
* Large Discount.
* Suspicious Transaction.

---

# 101. Notification Channels

دعم:

* In-App.
* Email.
* SMS.
* WhatsApp.
* Push Notifications.

مع Template Engine.

---

# 102. Fraud & Financial Controls

يجب تصميم Controls لكشف:

* Duplicate Invoice.
* Duplicate Supplier Invoice.
* Duplicate Payment.
* Unusual Refund.
* Unusual Discount.
* High-value Transaction.
* Repeated Cancellations.
* Backdated Transaction.
* Suspicious Stock Adjustment.

---

# 103. Segregation of Duties

مثال خطر:

```text
User creates supplier
+
User enters supplier invoice
+
User approves supplier invoice
+
User creates supplier payment
+
User approves supplier payment
```

يجب أن يدعم النظام Policies تمنع أو تحذر من هذا النوع من تضارب الصلاحيات.

---

# 104. Duplicate Supplier Invoice Detection

استخدم معايير مثل:

```text
Supplier
Invoice Number
Invoice Date
Amount
Currency
```

لمنع تكرار الفاتورة.

---

# 105. Master Data Management

يجب أن يكون هناك تنظيم واضح لـ:

* Customers.
* Suppliers.
* Items.
* Item Categories.
* Units.
* Warehouses.
* Branches.
* Companies.
* Accounts.
* Cost Centers.
* Profit Centers.
* Projects.
* Tax Codes.
* Payment Terms.
* Currencies.
* Banks.

---

# 106. Customer/Supplier Dual Role

يفضل تصميم Party Model بحيث Entity يمكن أن تكون:

```text
Customer
Supplier
Both
```

بدلاً من التكرار غير الضروري للبيانات عند الحاجة.

---

# 107. Address & Contact Management

دعم:

* Multiple Addresses.
* Billing Address.
* Shipping Address.
* Contact Persons.
* Phones.
* Emails.
* Tax Number.
* Registration Number.

---

# 108. Payment Terms

دعم:

```text
Immediate
Net 7
Net 15
Net 30
Net 60
Net 90
Custom
```

وكذلك Installments.

---

# 109. Due Date Calculation

Due Date يجب أن تحسب من Payment Terms وليس يدوياً فقط.

---

# 110. Accounting Date vs Document Date

يجب التمييز بين:

* Document Date.
* Posting Date.
* Due Date.
* Tax Date.
* Created Date.

---

# 111. Time Zone Handling

استخدم:

* UTC داخلياً للـ timestamps عند الحاجة.
* Company/Branch timezone للعرض والأعمال.
* Accounting Date بشكل واضح مستقل عن UTC Timestamp.

---

# 112. Business Document State Machine

كل Document يجب أن يمتلك State Machine واضحة.

مثلاً Sales Invoice:

```text
Draft
Pending Approval
Approved
Posted
Partially Paid
Paid
Partially Refunded
Refunded
Cancelled
Reversed
```

ولا تعتمد على مجموعة booleans غير منضبطة.

---

# 113. Validation Engine

Validation يجب أن يكون Domain-level وليس UI فقط.

مثلاً:

* Cannot post empty invoice.
* Cannot post unbalanced journal.
* Cannot post to closed period.
* Cannot sell inactive item.
* Cannot exceed credit limit without permission.
* Cannot sell unavailable serial number.
* Cannot use expired tax rule.

---

# 114. Accounting Integrity

يجب وجود Automated Integrity Checks.

مثل:

```text
Debit = Credit
AR Subledger = AR Control Account
AP Subledger = AP Control Account
Inventory Value = Inventory GL
Fixed Assets = Fixed Asset GL
```

---

# 115. Financial Reconciliation Center

يفضل توفير Reconciliation Dashboard يعرض:

* AR difference.
* AP difference.
* Inventory difference.
* Bank unreconciled.
* Tax difference.
* Fixed Asset difference.

---

# 116. Period-End Closing Checklist

يجب دعم Workflow أو Checklist لإغلاق الشهر:

```text
Bank Reconciliation
AR Review
AP Review
Inventory Valuation
Inventory Reconciliation
Depreciation
Accruals
Prepayments
FX Revaluation
Tax Review
Trial Balance Review
Period Close
```

---

# 117. Year-End Closing

دعم:

* Revenue Closing.
* Expense Closing.
* Retained Earnings Transfer.
* Closing Entries.
* New Fiscal Year Opening.
* Audit Logs.

---

# 118. Accruals

دعم تسجيل Expenses أو Revenue المستحق قبل وصول Invoice.

---

# 119. Prepayments

دعم:

* Prepaid Expenses.
* Deferred Revenue.

مع Schedules لتوزيعها على الفترات.

---

# 120. Financial Scheduling Engine

يجب أن يدعم Schedule Lines مثل:

```text
Total Prepayment: $12,000
12 Months
$1,000 / Month
```

ويولد Journals حسب الجدول.

---

# 121. Revenue Recognition Readiness

يفضل أن تكون Architecture قابلة مستقبلاً لدعم:

* Deferred Revenue.
* Revenue Schedules.
* Contract Revenue.
* Milestone Recognition.

---

# 122. Procurement Controls

دعم:

* Approval Limits.
* Approved Suppliers.
* Supplier Blacklist.
* Purchase Limits.
* Price Variance.
* Quantity Variance.
* Budget Validation.

---

# 123. Supplier Performance

قياس:

* Delivery On Time.
* Price Competitiveness.
* Quality.
* Return Rate.
* Average Lead Time.
* Invoice Accuracy.

---

# 124. Sales Controls

دعم:

* Minimum Price.
* Maximum Discount.
* Credit Limit.
* Profit Margin Validation.
* Restricted Items.
* Approval for Loss-making Sales.

---

# 125. Minimum Margin

يمكن وضع Rules مثل:

```text
Gross Margin < 10%
→ Require Manager Approval
```

---

# 126. Inventory Reservation

Sales Order يمكن أن يعمل Reserve للكمية.

يجب التمييز بين:

```text
On Hand
Reserved
Available
Incoming
```

---

# 127. Negative Stock

يجب أن يكون Configurable:

```text
Allow Negative Stock = true/false
```

لكن الافتراضي في نظام مالي قوي أن يمنع Negative Stock إلا في حالات محددة.

---

# 128. Backdated Inventory Transactions

يجب التعامل معها بحذر لأنها قد تغير:

* FIFO layers.
* Average Cost.
* COGS.
* Financial Statements.

يجب وضع Policies واضحة.

---

# 129. Inventory Cost Recalculation

إذا تم السماح Backdating، يجب أن تكون Architecture قادرة على Cost Recalculation / Reposting عند الحاجة.

---

# 130. Inventory Lots Cost Layers

خصوصاً في FIFO يجب الاحتفاظ بـ Cost Layers.

---

# 131. Landed Cost

ميزة مهمة جداً.

Purchase Cost قد يكون:

```text
Supplier Price
+ Shipping
+ Customs
+ Insurance
+ Handling
= Landed Cost
```

ويجب توزيع Landed Cost على Items حسب:

* Quantity.
* Weight.
* Value.
* Volume.
* Custom Allocation.

---

# 132. Additional Charges

دعم Charges مثل:

* Shipping.
* Customs.
* Insurance.
* Service Fees.
* Handling Fees.

مع تعريف إذا كانت:

* Inventory Cost.
* Expense.
* Recoverable.
* Taxable.

---

# 133. Inventory Write-Off

دعم أسباب:

* Damage.
* Expiry.
* Theft.
* Loss.
* Adjustment.

مع Approval + Accounting Entry.

---

# 134. Pricing History

يجب الاحتفاظ بتاريخ:

* Sales Prices.
* Purchase Prices.
* Discounts.
* Customer Agreements.
* Supplier Agreements.

---

# 135. Effective-Dated Configuration

أي Configuration مهم يجب أن يدعم:

```text
Effective From
Effective To
```

بدلاً من overwrite التاريخي.

خصوصاً:

* Tax rates.
* Exchange Rates.
* Prices.
* Discount Rules.
* Posting Rules.

---

# 136. Data Immutability

Historical Transaction يجب ألا يتغير تفسيره بسبب تعديل Master Data لاحقاً.

مثلاً Invoice قد تحتاج Snapshot من:

* Customer Name.
* Address.
* Tax Number.
* Item Description.
* Price.
* Tax.
* Exchange Rate.

بحيث التغيير المستقبلي لا يشوه المستند التاريخي.

---

# 137. Soft Delete for Master Data

Master Data المستخدمة في Transactions لا تحذف.

استخدم:

```text
Active
Inactive
Archived
```

---

# 138. Search

يجب دعم Global Search سريع على:

* Invoice Number.
* PO.
* Payment.
* Customer.
* Supplier.
* Item.
* Journal.
* Amount.
* Reference.

---

# 139. User Experience

الـ UI يجب أن يكون Enterprise-friendly.

دعم:

* Advanced tables.
* Filtering.
* Sorting.
* Saved Filters.
* Saved Views.
* Column Customization.
* Export.
* Bulk Actions.
* Keyboard-friendly workflows.
* Drill down.
* Breadcrumbs.
* Audit/history tabs.

---

# 140. Localization

يجب أن تكون Architecture قابلة لـ:

* Arabic.
* English.
* RTL.
* LTR.
* Localized Dates.
* Localized Numbers.
* Localized Currency.
* Localized Tax Labels.

---

# 141. SaaS Multi-Tenancy

إذا تم تشغيله SaaS، يجب عزل بيانات كل Tenant بشكل كامل.

يجب عدم الاعتماد فقط على Frontend filtering.

كل Query في Backend يجب أن يحترم Tenant Scope.

---

# 142. Database Security

يجب التفكير في:

* Tenant Isolation.
* Encryption at Rest.
* Encryption in Transit.
* Secret Management.
* Sensitive Data Protection.
* Least Privilege DB Access.

---

# 143. Authentication

دعم Architecture مناسبة لـ:

* JWT.
* Refresh Tokens.
* MFA.
* Session Management.
* Device Sessions.
* Password Policies.
* Account Lockout.

---

# 144. Session Security

دعم:

* Session Revocation.
* Force Logout.
* Device List.
* Last Login.
* Suspicious Login Detection.

---

# 145. Data Backup

يجب وجود Strategy لـ:

* Database Backup.
* File Backup.
* Point-in-Time Recovery.
* Offsite Backup.
* Backup Encryption.
* Backup Verification.
* Disaster Recovery.

---

# 146. Disaster Recovery

يجب تعريف:

* RPO.
* RTO.
* Failover Strategy.
* Recovery Procedure.

---

# 147. Logging

دعم Structured Logging.

مع:

* Correlation ID.
* Request ID.
* User ID.
* Tenant ID.
* Company ID.
* Entity ID.

---

# 148. Observability

دعم:

* Logs.
* Metrics.
* Traces.
* Health Checks.
* Alerts.

---

# 149. Performance

يجب تصميم النظام لتحمل:

* ملايين Transactions.
* ملايين Journal Lines.
* آلاف Customers.
* آلاف Suppliers.
* آلاف Items.
* عدة شركات وفروع ومستودعات.

---

# 150. Database Indexing

يجب وضع Index Strategy مدروسة خصوصاً على:

* TenantId.
* CompanyId.
* BranchId.
* AccountId.
* PostingDate.
* DocumentNumber.
* CustomerId.
* SupplierId.
* ItemId.
* WarehouseId.

---

# 151. Reporting Performance

لا تجعل Financial Reports الثقيلة تعتمد دائماً على Queries بدائية.

ادرس:

* Read Models.
* Reporting Tables.
* Materialized Views.
* Aggregation Tables.
* CQRS.
* Caching.

بدون التضحية بصحة البيانات.

---

# 152. CQRS Readiness

يمكن فصل:

```text
Write Model
Read Model
```

خصوصاً للتقارير والDashboards.

---

# 153. Domain-Driven Design

قسّم النظام إلى Bounded Contexts واضحة.

مثلاً:

```text
Accounting
Sales
Purchasing
Inventory
Treasury
Tax
Fixed Assets
Budgeting
CRM
Administration
Security
```

---

# 154. Recommended High-Level Architecture

```text
                    ERP / Financial System

                         API Layer
                             │
      ┌──────────────────────┼──────────────────────┐
      │                      │                      │
    Sales                Purchasing             Inventory
      │                      │                      │
      └──────────────────────┼──────────────────────┘
                             │
                      Domain Events
                             │
                     Accounting Engine
                             │
              ┌──────────────┼──────────────┐
              │              │              │
             GL             AR             AP
              │
        Journal Entries
              │
        Financial Reports
```

---

# 155. Module Structure

أريد النظام مقسماً تقريباً هكذا:

```text
Finance
│
├── General Ledger
├── Accounts Receivable
├── Accounts Payable
├── Cash Management
├── Banks
├── Treasury
├── Expenses
├── Fixed Assets
├── Tax
├── Budgeting
├── Reconciliation
└── Financial Reports


Sales
│
├── Quotations
├── Sales Orders
├── Reservations
├── Deliveries
├── Sales Invoices
├── Sales Returns
├── Customer Refunds
├── Pricing
└── Commissions


Purchasing
│
├── Purchase Requests
├── RFQ
├── Supplier Quotations
├── Supplier Comparison
├── Purchase Orders
├── Goods Receipt
├── Purchase Invoices
├── Purchase Returns
└── Supplier Payments


Inventory
│
├── Items
├── Categories
├── Warehouses
├── Locations
├── Stock
├── Reservations
├── Transfers
├── Stock Counts
├── Adjustments
├── Batches
├── Serials
├── Expiry
├── Valuation
└── Landed Cost


Administration
│
├── Tenants
├── Companies
├── Branches
├── Fiscal Years
├── Fiscal Periods
├── Currencies
├── Exchange Rates
├── Cost Centers
├── Profit Centers
├── Financial Dimensions
├── Approval Workflows
├── Posting Profiles
├── Number Sequences
├── Users
├── Roles
├── Permissions
├── Audit Logs
└── System Settings
```

---

# 156. Critical Domain Rule

الـ General Ledger يجب أن يكون **Single Source of Truth** للAccounting.

لكن Subledgers تبقى مسؤولة عن التفاصيل التشغيلية.

مثلاً:

```text
Customer Invoice
→ AR Subledger
→ Accounting Event
→ General Ledger
```

---

# 157. Never Allow Silent Financial Mutation

أي تغيير Financial Material يجب أن يكون واضحاً.

ممنوع:

* تغيير Posted Invoice silently.
* تغيير Paid Amount manually.
* تعديل Journal Balance مباشرة.
* تعديل Inventory Cost بدون أثر.
* حذف Payment لإخفاء أثره.

---

# 158. Reversal-Based Corrections

استخدم:

```text
Original Transaction
        ↓
Reversal
        ↓
Corrected Transaction
```

مع ربط الثلاثة ببعض.

---

# 159. Reference System

يجب دعم:

* Internal Reference.
* External Reference.
* Customer Reference.
* Supplier Reference.
* Bank Reference.
* Source Document Reference.

---

# 160. Notes & Comments

كل Transaction يمكن أن يحتوي:

* Internal Notes.
* External Notes.
* Approval Comments.
* Rejection Reason.
* Cancellation Reason.
* Reversal Reason.

---

# 161. Change History

إضافة History Tab لكل Business Document يعرض:

```text
Created
Edited
Submitted
Approved
Posted
Paid
Cancelled
Reversed
```

مع المستخدم والتاريخ.

---

# 162. Batch Processing

يجب دعم عمليات Bulk مثل:

* Post multiple journals.
* Approve multiple invoices.
* Pay multiple supplier invoices.
* Export multiple statements.
* Generate recurring transactions.

مع الحفاظ على Atomicity المناسبة.

---

# 163. Background Jobs

العمليات الثقيلة يجب ألا تحبس Request.

مثل:

* Report generation.
* Large imports.
* Recurring transactions.
* Currency revaluation.
* Depreciation.
* Notifications.

استخدم Job Processing Architecture مناسبة.

---

# 164. Idempotent Background Processing

أي Background Job مالي يجب أن يكون Idempotent حتى لا يكرر Posting.

---

# 165. Event Outbox Pattern

إذا استخدمت Events أو Message Broker، استخدم Transactional Outbox Pattern أو ما يعادله حتى لا يحدث:

```text
Database committed
BUT event lost
```

أو:

```text
event sent
BUT transaction rolled back
```

---

# 166. Inbox / Deduplication

عند استهلاك Events الخارجية، يجب منع Duplicate Processing.

---

# 167. Event Versioning

Domain Events يجب أن تكون Versionable مستقبلاً.

---

# 168. API Versioning

دعم:

```text
/api/v1/
/api/v2/
```

أو Strategy مناسبة بدون كسر integrations القديمة.

---

# 169. Validation Errors

استخدم Standard Error Format.

مثلاً:

* Validation Error.
* Business Rule Error.
* Authorization Error.
* Concurrency Error.
* Not Found.
* Conflict.

---

# 170. Error Handling

Financial Operations يجب ألا تفشل جزئياً.

إما:

```text
Complete Success
```

أو:

```text
Rollback
```

في الأماكن التي تتطلب Transactional Consistency.

---

# 171. Database Transactions

استخدم Database Transaction عندما تشمل العملية عدة تغييرات يجب أن تنجح كوحدة واحدة.

مثلاً Posting Invoice:

```text
Invoice Posted
+
AR Transaction
+
Tax Transaction
+
Journal Entry
```

إما أن تنجح كلها أو تفشل كلها.

---

# 172. Document Posting

يجب فصل:

```text
Save Draft
```

عن:

```text
Post
```

لأن Posting عملية Financial Commitment.

---

# 173. Preview Posting

ميزة ممتازة:

قبل Post، يستطيع المستخدم رؤية:

```text
Accounting Preview
```

مثل:

```text
Dr Customer AR       1,160
    Cr Sales         1,000
    Cr VAT             160
```

---

# 174. Posting Validation

قبل Posting:

* Fiscal Period Open.
* Balanced Journal.
* Accounts Active.
* Required Dimensions Present.
* Tax valid.
* Currency Rate Available.
* Credit rules passed.
* Budget rules passed.
* Approval completed.

---

# 175. Control Accounts

AR/AP Control Accounts لا يسمح عادةً للمستخدم بعمل Manual Posting عليها بشكل حر.

يجب أن يكون ذلك Configurable.

---

# 176. Journal Templates

دعم Journal Templates للعمليات المتكررة.

---

# 177. Recurring Journals

دعم:

```text
Monthly
Quarterly
Annually
Custom
```

---

# 178. Attach Source Evidence

يفضل أن كل Manual Journal يسمح بإرفاق Supporting Documents.

---

# 179. Accounting Notes

يمكن إضافة Explanation لكل Journal Line أو Journal Header.

---

# 180. Bank Feeds

Architecture قابلة مستقبلاً لربط Bank Feeds APIs.

---

# 181. Automatic Reconciliation Rules

مثلاً:

```text
Amount Exact Match
+
Reference Match
+
Date Within ±2 Days
```

---

# 182. Payment Gateway Reconciliation

يجب دعم مستقبلاً:

```text
Orders
Payments
Gateway Fees
Settlements
Bank Deposits
Refunds
Chargebacks
```

---

# 183. Chargebacks

في حال Payment Gateways يجب أن تكون Architecture جاهزة للـ Chargeback.

---

# 184. Sales Return Accounting

Sales Return يجب أن يعكس:

* Revenue.
* Tax.
* Receivable/Cash.
* Inventory.
* COGS.

عند إعادة البضاعة فعلياً.

---

# 185. Purchase Return Accounting

Purchase Return يجب أن يعكس:

* Inventory.
* Payable.
* Tax.
* Supplier balance.

---

# 186. Partial Returns

دعم Partial Return على Line Level وQuantity Level.

---

# 187. Order-to-Cash

صمم Sales كعملية كاملة:

```text
Quote
→ Order
→ Reserve
→ Deliver
→ Invoice
→ Collect
→ Reconcile
```

---

# 188. Procure-to-Pay

صمم Purchasing كعملية:

```text
Request
→ Approve
→ RFQ
→ Compare
→ Order
→ Receive
→ Invoice
→ Match
→ Pay
→ Reconcile
```

---

# 189. Record-to-Report

Finance Workflow:

```text
Business Transactions
→ Journals
→ Reconciliations
→ Adjustments
→ Period Close
→ Financial Statements
```

---

# 190. Multi-Warehouse Costing Considerations

يجب تحديد هل Costing:

* Company-wide.
* Warehouse-specific.
* Branch-specific.

ولا يتم اتخاذ القرار ضمنياً.

---

# 191. Stock Transfer Cost

نقل المخزون لا يجب أن يخلق Revenue.

لكن قد توجد Accounting Effects عند:

* Intercompany transfer.
* Cross-company transfer.
* Transfer charges.

---

# 192. Approval Delegation

دعم:

```text
Approver on leave
→ Delegates approval authority
```

لفترة محددة.

---

# 193. Approval Escalation

إذا Approval لم يُنفذ خلال فترة:

```text
Escalate
→ Higher Manager
```

---

# 194. Approval Audit

سجل:

* Who approved.
* When.
* What amount.
* Approval level.
* Comments.
* Delegation if used.

---

# 195. Configuration Audit

ليس فقط Transactions.

أي تغيير في:

* Tax.
* Posting Profile.
* Exchange Rate.
* Number Sequence.
* Permissions.
* Workflow.

يجب تسجيله.

---

# 196. Historical Reporting

تغيير اسم Account أو Customer لاحقاً يجب ألا يكسر إمكانية فهم التقارير التاريخية.

---

# 197. Reporting Date Filters

دعم:

* Today.
* This Week.
* This Month.
* This Quarter.
* This Fiscal Year.
* Last Fiscal Year.
* Custom Period.

---

# 198. Comparative Reporting

مثلاً:

```text
Jan 2026
vs
Jan 2025

Actual
vs
Budget

Actual
vs
Forecast
```

---

# 199. Export Security

ليس كل من يرى Report يجب أن يستطيع Export.

اجعل Export Permission مستقلة.

---

# 200. Audit Reports

دعم:

* User Activity.
* Posting Activity.
* Reversed Transactions.
* Cancelled Documents.
* Changed Master Data.
* Approval History.
* High-Risk Transactions.

---

# 201. Financial Health KPIs

Dashboard يمكن أن يحتوي:

* Current Ratio.
* Quick Ratio.
* Gross Margin.
* Net Margin.
* DSO.
* DPO.
* Inventory Turnover.
* Working Capital.
* Cash Conversion Cycle.

---

# 202. Aging KPIs

* Average Days to Collect.
* Average Days to Pay.
* Overdue Receivable %.
* Overdue Payable %.

---

# 203. Inventory KPIs

* Inventory Turnover.
* Days Inventory Outstanding.
* Stockout Rate.
* Dead Stock Value.
* Expired Stock Value.

---

# 204. SaaS Subscription Readiness

إذا تم تحويل النظام إلى SaaS مستقبلاً، Architecture لا يجب أن تمنع:

* Subscription Plans.
* Feature Flags.
* Usage Limits.
* Tenant Provisioning.

لكن لا تخلط Billing الخاص بالنظام مع Business Financial Accounting إلا بشكل منظم.

---

# 205. Feature Flags

استخدم Feature Flags للModules الكبيرة بدلاً من تفرعات كود عشوائية.

---

# 206. Configuration vs Customization

فضّل:

```text
Configuration
```

على:

```text
Custom code per customer
```

حيث أمكن.

---

# 207. Extensibility

يجب أن يمكن إضافة Modules مستقبلاً مثل:

* Payroll.
* Manufacturing.
* MRP.
* CRM.
* Projects.
* Service Management.
* POS.
* E-Commerce.
* HIS.
* Logistics.
* Restaurant.
* Hospitality.

بدون إعادة بناء Financial Core.

---

# 208. Payroll Integration

عند إضافة Payroll مستقبلاً يجب أن يرسل Accounting Events مثل:

```text
PayrollPosted
```

والـ Accounting Engine ينشئ:

```text
Salary Expense
Employee Payables
Tax Payables
Social Security Payables
```

---

# 209. Manufacturing Integration

عند إضافة Manufacturing:

```text
Raw Materials
WIP
Finished Goods
Manufacturing Variance
```

يجب أن تتكامل مع Inventory وGL.

---

# 210. Project Accounting Readiness

دعم:

* Project Revenue.
* Project Expense.
* Project Profit.
* Project Budget.
* Project Cost Allocation.

---

# 211. Data Migration

يجب توفير Migration Strategy لاستيراد:

* COA.
* Customers.
* Suppliers.
* Items.
* Opening Balances.
* Outstanding Invoices.
* Outstanding Bills.
* Inventory.
* Assets.

مع:

* Validation.
* Preview.
* Error Report.
* Import Log.
* Rollback strategy قبل final posting.

---

# 212. Import Staging

لا تدخل Imported Financial Data مباشرة إلى الجداول النهائية.

يفضل:

```text
Upload
→ Staging
→ Validate
→ Review
→ Approve
→ Commit/Post
```

---

# 213. Data Quality

اكتشف:

* Duplicate Customers.
* Duplicate Suppliers.
* Duplicate Items.
* Invalid Tax IDs.
* Missing Accounts.
* Invalid Currency.
* Invalid Opening Balances.

---

# 214. Trial Balance Integrity

بعد Migration يجب أن يكون:

```text
Total Debit = Total Credit
```

---

# 215. Non-Functional Requirements

يجب أن يغطي التصميم:

* Security.
* Scalability.
* Reliability.
* Availability.
* Maintainability.
* Testability.
* Observability.
* Performance.
* Recoverability.
* Auditability.

---

# 216. Testing Requirements

أريد:

* Unit Tests.
* Domain Tests.
* Integration Tests.
* API Tests.
* Accounting Rule Tests.
* Posting Tests.
* Concurrency Tests.
* Idempotency Tests.
* Permission Tests.
* End-to-End Tests.

---

# 217. Accounting Test Cases

اختبر سيناريوهات مثل:

```text
Normal Sale
Cash Sale
Credit Sale
Partial Payment
Overpayment
Sales Return
Partial Return
Purchase
Purchase Return
Supplier Payment
Tax Inclusive
Tax Exclusive
Multi-Currency
FX Gain
FX Loss
Stock Adjustment
Depreciation
Period Closing
Reversal
```

---

# 218. Balance Invariants

ضع Domain Invariants مثل:

```text
Journal Debit = Journal Credit
Allocated Payment <= Payment Amount
Returned Quantity <= Sold Quantity
Received Quantity <= Allowed PO Quantity + tolerance
```

---

# 219. Database Architecture Deliverables

أريد منك تصميم:

* Aggregate Roots.
* Entities.
* Value Objects.
* Enums.
* Domain Events.
* Database Tables.
* Primary Keys.
* Foreign Keys.
* Unique Constraints.
* Indexes.
* Check Constraints.
* Relationships.
* Delete Behaviors.
* Concurrency Tokens.
* Audit Columns.

---

# 220. Avoid Generic Base Entity Abuse

لا تجعل Domain Model مجرد:

```text
BaseEntity
CreatedAt
UpdatedAt
```

ثم CRUD.

استخدم Domain Modeling حقيقي.

---

# 221. Transaction Snapshot

عند Posting، خزن المعلومات اللازمة حتى يمكن إعادة بناء المستند التاريخي حتى لو تغير Master Data.

---

# 222. Business Rules

كل Rule مهم يجب أن يكون صريحاً.

لا تعتمد على UI لمنع الأخطاء.

Backend Domain Layer هو السلطة النهائية.

---

# 223. Service Boundaries

وضح من يملك البيانات.

مثلاً:

```text
Inventory owns stock quantity.
Accounting owns GL.
Sales owns sales documents.
Purchasing owns procurement documents.
```

ولا تسمح لأكثر من Module بأن يكون Source of Truth لنفس الشيء.

---

# 224. Avoid Distributed Monolith

إذا استخدمت Modular Monolith، حافظ على Boundaries حقيقية.

لا تجعل كل Module يستخدم DbSet الخاص بالآخر مباشرة.

---

# 225. Initial Deployment Recommendation

إذا لم يكن هناك سبب حقيقي لـ Microservices، ابدأ بـ:

```text
Modular Monolith
```

مع Boundaries قوية وDomain Events.

بحيث يمكن استخراج Services لاحقاً.

لا تستخدم Microservices لمجرد أنها Enterprise.

---

# 226. Eventual Consistency

حدد بوضوح أين يمكن استخدام Eventual Consistency وأين يجب Strong Consistency.

Financial Posting داخل نفس Accounting Transaction يجب أن يبقى Strongly Consistent قدر الإمكان.

---

# 227. Source-of-Truth Rules

حدد Source of Truth لكل شيء:

```text
GL Balance → General Ledger
Customer Invoice Balance → AR
Stock Quantity → Inventory
Customer Credit Exposure → AR/Credit Engine
```

---

# 228. Caching

لا تستخدم Cache لمصدر Financial Truth بطريقة قد تعيد بيانات قديمة دون وضوح.

Cache مناسب لـ:

* Lookups.
* Dashboards.
* Read Models.

مع Invalidations مدروسة.

---

# 229. Sequence of Implementation

لا تبدأ بالواجهات.

أريد ترتيب هندسي:

```text
1. Domain Model
2. Accounting Model
3. Database Architecture
4. Accounting Rules
5. Posting Engine
6. Financial Dimensions
7. Fiscal Periods
8. Security/Audit
9. AR/AP
10. Inventory
11. Sales
12. Purchasing
13. Cash/Bank
14. Tax
15. Assets
16. Budget
17. Reporting
18. UI
19. Integrations
```

---

# 230. Primary Design Goal

الهدف ليس:

> تشغيل أول فاتورة بسرعة.

الهدف:

> إنشاء Financial Platform صحيحة وقابلة للتوسع لسنوات بدون إعادة كتابة القلب المحاسبي.

---

# 231. No Simplification Rule

عندما أعطيك Module لتصممه أو تطوره:

لا تختصر Requirements.

لا تقل:

> يمكن إضافتها لاحقاً.

إذا كانت Requirement أساسية في هذا المستند، يجب أخذها بالحسبان في Architecture منذ البداية حتى لو Implementation سيتم على مراحل.

---

# 232. Implementation Phases

يمكن تقسيم التطوير إلى Phases، لكن Architecture النهائية يجب أن تستوعب كامل النظام.

مثال:

```text
Phase 1
Financial Core

Phase 2
Sales + Purchasing + Inventory

Phase 3
Advanced Finance

Phase 4
Analytics + Automation

Phase 5
Enterprise Extensions
```

لكن لا تصمم Phase 1 بشكل يمنع Phase 5.

---

# 233. Documentation

أريد Documentation تشمل:

* Architecture Decisions.
* Domain Rules.
* Accounting Rules.
* Database Relationships.
* Posting Rules.
* API Contracts.
* Workflows.
* State Machines.
* Permission Model.
* Deployment Architecture.
* Backup Strategy.
* Disaster Recovery.

---

# 234. Architecture Decision Records — ADR

أي قرار مهم مثل:

```text
FIFO vs Average Cost support
Modular Monolith
Event Outbox
Posting Architecture
Tenant Isolation
```

يجب توثيقه مع السبب والTrade-offs.

---

# 235. Final Required Deliverables

عند بدء التصميم، لا تعطيني كلاماً عاماً فقط.

أريد منك إخراج:

## A. Complete Module Map

كل Module وSubmodule.

## B. Domain Model

جميع Entities وعلاقاتها.

## C. Database Schema

الجداول والعلاقات والمفاتيح.

## D. Accounting Architecture

كيف تتحول Business Transactions إلى Journals.

## E. Posting Rules

لكل نوع Transaction.

## F. Financial Events

كل Domain/Financial Event.

## G. State Machines

لكل Business Document.

## H. Security Architecture

Roles + Permissions + Data Scope.

## I. Audit Architecture

كل ما يجب تسجيله.

## J. Approval Workflow Architecture

مع Rules وConditions.

## K. Reporting Architecture

Operational + Financial + Analytical.

## L. API Architecture

Endpoints والPatterns المطلوبة.

## M. Concurrency Strategy

كيفية منع Race Conditions.

## N. Idempotency Strategy

خصوصاً Financial APIs.

## O. Multi-Tenant Strategy

Tenant / Company / Branch isolation.

## P. Multi-Currency Strategy

Exchange rate + FX gain/loss.

## Q. Inventory Valuation Architecture

FIFO / Weighted Average / Cost Layers.

## R. Tax Engine

Tax rules and posting.

## S. Discount Engine

Discount calculation and precedence.

## T. Document Numbering

Sequence architecture.

## U. Reconciliation Engine

Bank + AR + AP + Inventory + Assets.

## V. Background Processing

Jobs, retries, idempotency.

## W. Integration Architecture

API / Webhook / Events.

## X. Testing Strategy

Functional + Accounting + Security + Performance.

## Y. Deployment Strategy

On-Premise / Cloud / SaaS readiness.

## Z. Implementation Roadmap

بترتيب Dependencies الصحيح.

---

# 236. Final Architecture Principle

أريد أن يكون النظام في النهاية بالشكل المنطقي التالي:

```text
                    Business Operations
                           │
        ┌──────────────────┼──────────────────┐
        │                  │                  │
      Sales            Purchasing         Inventory
        │                  │                  │
        └──────────────────┼──────────────────┘
                           │
                     Domain Events
                           │
                  Financial Event Layer
                           │
                   Accounting Engine
                           │
            ┌──────────────┼──────────────┐
            │              │              │
           GL             AR             AP
            │
       Journal Entries
            │
       Reconciliation
            │
       Period Closing
            │
     Financial Statements
            │
      Analytics & KPIs
```

---

# 237. Ultimate Objective

أريد بناء نظام:

> لا يعتمد على شاشات CRUD، بل على Financial Domain Model صحيح.

> لا يسمح بتشويه التاريخ المالي.

> كل Financial Transaction قابلة للتتبع من المصدر إلى القيد والعكس.

> كل Posted Document immutable من الناحية المالية.

> كل Correction يتم باستخدام Reversal أو Adjustment صحيح.

> كل Module ينتج Domain/Financial Events.

> Accounting Engine هو المسؤول المركزي عن Posting.

> جميع القيود Double Entry.

> كل العمليات الحساسة مؤمنة بصلاحيات وApproval وAudit Trail.

> النظام Multi-Company وMulti-Branch وMulti-Currency من الأساس.

> كل Calculation مالي يستخدم Decimal Precision صحيح.

> كل Financial API تراعي Idempotency وConcurrency.

> التقارير يمكن Drill Down منها حتى Source Transaction.

> Subledgers قابلة للمصالحة مع General Ledger.

> Tax وDiscount وApproval وPosting وNumbering مبنية كـ Engines قابلة للConfiguration.

> Architecture لا تتقيد بعميل أو شركة أو دولة واحدة.

> النظام مصمم ليبقى قابلاً للتوسع والصيانة لسنوات طويلة.

---

# Final Instruction

لا تبدأ بإعطائي واجهات أو صفحات.

ابدأ من:

```text
Domain
↓
Accounting Rules
↓
Entities
↓
Database
↓
Financial Events
↓
Posting Engine
↓
Workflows
↓
APIs
↓
UI
```

وعندما يوجد أكثر من خيار معماري:

1. اشرح الخيارات.
2. اشرح Trade-offs.
3. اختر الأنسب لنظام Enterprise Financial System.
4. اشرح لماذا.
5. لا تختار الحل الأسهل فقط لأنه أسرع في التنفيذ.

تعامل مع المشروع على أنه **منتج ERP تجاري طويل الأجل** وليس مشروع Demo أو MVP مؤقت.

أي قرار معماري يجب تقييمه بناءً على:

```text
Financial Correctness
Data Integrity
Auditability
Security
Scalability
Performance
Maintainability
Extensibility
Operational Reliability
```

وأي تصميم تقترحه يجب ألا يكسر أياً من هذه المبادئ.
