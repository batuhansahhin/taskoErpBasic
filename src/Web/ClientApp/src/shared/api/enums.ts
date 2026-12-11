export type DocumentStatus = 'Draft' | 'Posted';

export type StockDocumentType =
  | 'ManualEntry'
  | 'ReturnIn'
  | 'WasteOut'
  | 'CountDiff'
  | 'MarketplaceSale'
  | 'B2BSale'
  | 'OpeningEntry'
  | 'Transfer'
  | 'ManualOut'
  | 'InternalConsumption'
  | 'OtherIn'
  | 'OtherOut';

export type SalesChannel = 'Store' | 'Trendyol' | 'Hepsiburada' | 'Ciceksepeti' | 'B2C' | 'B2B';

export type PartyKind = 'Person' | 'Company';
export type PartyAddressType = 'Invoice' | 'Delivery';
export type PartyContactType = 'Mobile' | 'Phone' | 'Email';
export type RiskLimitAction = 'Warn' | 'Block';

export type PaymentMethod = 'Cash' | 'Card' | 'Credit' | 'Transfer';

/** Kasa kartı tipi (backend `CashAccountType`). POS ve teminat kasası kapsam dışı. */
export type CashAccountType = 'Cash' | 'CompanyCreditCard';

/** Banka hesap tipi (backend `BankAccountType`). Basic'te yalnız Checking (vadesiz) açılır. */
export type BankAccountType = 'Checking' | 'Savings' | 'Credit';

export type CustomerLedgerEntryType = 'CreditSale' | 'Collection' | 'ReturnCredit' | 'OpeningBalance' | 'FinanceDocument';

export type SupplierLedgerEntryType = 'PurchasePayable' | 'Payment' | 'OpeningBalance' | 'FinanceDocument';

/** Finans fişi tipi (backend `FinanceDocumentType`). */
export type FinanceDocumentType =
  | 'Collection'
  | 'Payment'
  | 'IncomingTransfer'
  | 'OutgoingTransfer'
  | 'Virement'
  | 'Opening'
  | 'Expense'
  | 'ExpenseRefund';

/** Finans fişi satırının kartı (backend `FinanceAccountKind`). */
export type FinanceAccountKind = 'Customer' | 'Supplier' | 'Cash' | 'Bank' | 'Expense';

/** Satır tarafı: borç veya alacak (backend `FinanceSide`). */
export type FinanceSide = 'Debit' | 'Credit';

export type EArchiveProvider = 'TrendyolEFaturam' | 'Qnb' | 'Parasut' | 'Manual';

export type MarketplaceOperationType = 'OrderPull' | 'StockPush' | 'ConnectionTest';

export type MarketplaceOrderStatus = 'New' | 'Packed' | 'Shipped' | 'Cancelled';

export type PaymentStatus = 'None' | 'Pending' | 'Paid' | 'Failed';

export type MarketplaceSyncStatus = 'Queued' | 'Synced' | 'Failed';
