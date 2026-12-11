import { http } from '../../../shared/api/httpClient';
import type {
  BankAccountType,
  CashAccountType,
  CustomerLedgerEntryType,
  DocumentStatus,
  EArchiveProvider,
  FinanceAccountKind,
  FinanceDocumentType,
  FinanceSide,
  PartyAddressType,
  PartyContactType,
  PartyKind,
  PaymentMethod,
  RiskLimitAction,
  StockDocumentType,
  SupplierLedgerEntryType,
} from '../../../shared/api/enums';

export type PartyResource = 'Customers' | 'Suppliers';

export type PartyListItem = {
  id: number;
  code: string;
  name: string;
  partyKind: PartyKind;
  accountCategory: string;
  taxNumber?: string | null;
  phone?: string | null;
  isEInvoiceTaxpayer: boolean;
  isEDespatchTaxpayer: boolean;
  creditLimit?: number;
  isActive: boolean;
  /** Pozitif: müşteri bize borçlu / biz tedarikçiye borçluyuz. */
  balance: number;
};

export type CustomerListItem = PartyListItem & {
  phone?: string | null;
  creditLimit: number;
  isActive: boolean;
};

export type PartyForm = { nextCode: string };

export type LedgerItem<TEntryType extends string> = {
  id: number;
  entryType: TEntryType;
  transactionDate: string;
  amount: number;
  paymentMethod?: PaymentMethod | null;
  documentNo?: string | null;
  note?: string | null;
};

export type CustomerLedgerItem = LedgerItem<CustomerLedgerEntryType>;
export type SupplierLedgerItem = LedgerItem<SupplierLedgerEntryType>;

export type PartyAddress = {
  addressType: PartyAddressType;
  isPrimary: boolean;
  country?: string | null;
  city?: string | null;
  district?: string | null;
  neighbourhood?: string | null;
  street?: string | null;
  buildingNo?: string | null;
  doorNo?: string | null;
  freeText?: string | null;
  postalCode?: string | null;
};

export type PartyContact = { contactType: PartyContactType; value: string };

export type PartyContactPerson = {
  fullName: string;
  department?: string | null;
  role?: string | null;
  phone?: string | null;
  mobilePhone?: string | null;
  email?: string | null;
  isActive: boolean;
};

export type PartyBankAccount = {
  bankName: string;
  branchName?: string | null;
  iban: string;
  isActive: boolean;
};

export type PartyInfoNote = {
  reason?: string | null;
  noteDate: string;
  staffName?: string | null;
  alert: boolean;
  isActive: boolean;
  content?: string | null;
};

export type PartyContract = {
  contractNo: string;
  startDate?: string | null;
  endDate?: string | null;
  amount: number;
};

/** Müşteri ve tedarikçi kartının ortak alanları (Tasko ERP Basic, yalnız TL kart yapısı). */
export type PartyCardFields = {
  name: string;
  partyKind: PartyKind;
  accountCategory?: string | null;
  accountType?: string | null;
  title?: string | null;
  firstName?: string | null;
  lastName?: string | null;
  taxOffice?: string | null;
  taxNumber?: string | null;
  sector?: string | null;
  usedOnInvoice: boolean;
  onlineReconciliation: boolean;
  isEInvoiceTaxpayer: boolean;
  isEDespatchTaxpayer: boolean;
  paymentTermDays: number;
  defaultPaymentMethod?: PaymentMethod | null;
  discountRate: number;
  vatExempt: boolean;
  note?: string | null;
  addresses: PartyAddress[];
  contacts: PartyContact[];
  contactPersons: PartyContactPerson[];
  bankAccounts: PartyBankAccount[];
  infoNotes: PartyInfoNote[];
  contracts: PartyContract[];
};

export type SupplierDetail = PartyCardFields & {
  id: number;
  code: string;
  accountCategory: string;
  isActive: boolean;
  codeLocked: boolean;
  balance: number;
  entries: SupplierLedgerItem[];
};

export type CustomerDetail = Omit<SupplierDetail, 'entries'> & {
  creditLimit: number;
  riskLimitAction: RiskLimitAction;
  isBlacklisted: boolean;
  openOrderTotal: number;
  entries: CustomerLedgerItem[];
};

export type CustomerSaveBody = PartyCardFields & {
  creditLimit: number;
  riskLimitAction: RiskLimitAction;
  isBlacklisted: boolean;
};

export type PartyMonthlySummaryRow = {
  month: number;
  debitTotal: number;
  creditTotal: number;
  balance: number;
  direction: string;
};

export type PartyMovementStatusRow = {
  category: string;
  debit: number;
  credit: number;
  percentage: number;
  total: number;
  balance: number;
};

export type PartySummaryReport = {
  year: number;
  availableYears: number[];
  monthlyDebtCredit: PartyMonthlySummaryRow[];
  movementStatuses: PartyMovementStatusRow[];
};

export type PartyBalance = { balance: number };

export type EArchivePoolItem = {
  id: number;
  documentNo: string;
  documentType: StockDocumentType;
  /** Mağaza, Vitrin, pazaryeri adı veya İade. */
  channel: string;
  documentDate: string;
  customerName: string;
  total: number;
  isInvoiced: boolean;
  invoiceNo?: string | null;
  provider?: EArchiveProvider | null;
  isDemo: boolean;
  sourceDocumentNo?: string | null;
  sourceInvoiceNo?: string | null;
  cancelledInvoiceNo?: string | null;
  /** Son fatura kesme günü: teslimden itibaren 7 gün. */
  invoiceDueDate: string;
  /** Faturalanmamış ve son fatura kesme günü geçmiş. */
  isOverdue: boolean;
  /** Faturalanmamış ve son fatura kesme gününe 2 gün veya daha az kaldı. */
  isDueSoon: boolean;
  ettn?: string | null;
  pdfUrl?: string | null;
  /** Son kesim denemesinin hatası. */
  error?: string | null;
  errorAt?: string | null;
  /** VKN, TCKN veya nihai tüketici (11111111111). */
  receiverTaxNumber: string;
  receiverTaxNumberMissing: boolean;
};

export type EArchivePoolStatus = 'Pending' | 'Issued' | 'Failed';

export type EArchivePoolCounts = { pending: number; issued: number; failed: number };

export type IssuedEArchiveInvoice = {
  documentId: number;
  documentNo: string;
  success: boolean;
  invoiceNo: string;
  error?: string | null;
  ettn?: string | null;
  pdfUrl?: string | null;
  isDemo: boolean;
};

export type EArchiveCredential = {
  provider: EArchiveProvider;
  baseUrl: string;
  apiKey: string;
  apiSecret: string;
  companyOrSupplierId: string;
  hasApiKey: boolean;
};

/** Faturayı entegratör portalında kesmek için gereken veriler. */
export type EArchiveInvoiceDetails = {
  documentId: number;
  documentNo: string;
  documentDate: string;
  channel: string;
  orderNumber?: string | null;
  receiverKind: 'Bireysel' | 'Kurumsal';
  receiverName: string;
  receiverTaxNumber: string;
  receiverTaxNumberMissing: boolean;
  address?: string | null;
  phone?: string | null;
  lines: { name: string; quantity: number; unitPrice: number; vatRate: number; amount: number }[];
  total: number;
  referenceInvoiceNo?: string | null;
  internetSale?: {
    webAddress: string;
    paymentMethod: string;
    paymentDate: string;
    carrierName?: string | null;
    carrierTaxNumber?: string | null;
    despatchDate: string;
  } | null;
  /** Eksik zorunlu bilgi; doluysa fatura bu haliyle kesilmemeli. */
  warning?: string | null;
};

export type ExternalInvoiceInput = { invoiceNo: string; invoiceDate: string; ettn: string; file: File };

export function getEArchiveInvoiceDetails(documentId: number) {
  return http<EArchiveInvoiceDetails>(`/api/e-archive-invoices/${documentId}/details`);
}

export function attachExternalInvoice(documentId: number, input: ExternalInvoiceInput) {
  const body = new FormData();
  body.append('invoiceNo', input.invoiceNo.trim());
  body.append('invoiceDate', input.invoiceDate);
  if (input.ettn.trim()) body.append('ettn', input.ettn.trim());
  body.append('file', input.file);
  return http<{ documentId: number; invoiceNo: string; pdfUrl: string }>(`/api/e-archive-invoices/${documentId}/external-invoice`, { method: 'POST', body });
}

export function listParties(resource: PartyResource) {
  return http<PartyListItem[]>(`/api/${resource}`);
}

export function getPartyForm(resource: PartyResource) {
  return http<PartyForm>(`/api/${resource}/form`);
}

export function saveParty(resource: PartyResource, body: PartyCardFields | CustomerSaveBody, id?: number) {
  return http<number | null>(id ? `/api/${resource}/${id}` : `/api/${resource}`, {
    method: id ? 'PUT' : 'POST',
    body: JSON.stringify(body),
  });
}

export function getSupplier(id: number) {
  return http<SupplierDetail>(`/api/Suppliers/${id}`);
}

export function updateSupplier(id: number, body: PartyCardFields & { code: string; isActive: boolean }) {
  return http(`/api/Suppliers/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteSupplier(id: number) {
  return http(`/api/Suppliers/${id}`, { method: 'DELETE' });
}

export function getCustomer(id: number) {
  return http<CustomerDetail>(`/api/Customers/${id}`);
}

export function getPartySummaryReport(resource: PartyResource, id: number, year?: number) {
  const query = year ? `?year=${year}` : '';
  return http<PartySummaryReport>(`/api/${resource}/${id}/summary-report${query}`);
}

export function collectFromCustomer(id: number, body: unknown) {
  return http<PartyBalance>(`/api/Customers/${id}/collections`, { method: 'POST', body: JSON.stringify(body) });
}

export function paySupplier(id: number, body: unknown) {
  return http<PartyBalance>(`/api/Suppliers/${id}/payments`, { method: 'POST', body: JSON.stringify(body) });
}

export function recordSupplierOpeningBalance(id: number, body: unknown) {
  return http<PartyBalance>(`/api/Suppliers/${id}/opening-balance`, { method: 'POST', body: JSON.stringify(body) });
}

export function updateCustomer(id: number, body: CustomerSaveBody & { code: string; isActive: boolean }) {
  return http(`/api/Customers/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteCustomer(id: number) {
  return http(`/api/Customers/${id}`, { method: 'DELETE' });
}


export function recordOpeningBalance(id: number, body: unknown) {
  return http<PartyBalance>(`/api/Customers/${id}/opening-balance`, { method: 'POST', body: JSON.stringify(body) });
}

export function listCustomers() {
  return http<CustomerListItem[]>('/api/Customers');
}

export function listEArchivePool(status: EArchivePoolStatus) {
  return http<EArchivePoolItem[]>(`/api/e-archive-invoices?status=${status}`);
}

export function getEArchivePoolCounts() {
  return http<EArchivePoolCounts>('/api/e-archive-invoices/counts');
}

export function issueEArchiveInvoices(body: unknown) {
  return http<IssuedEArchiveInvoice[]>('/api/e-archive-invoices', { method: 'POST', body: JSON.stringify(body) });
}

/** Sprint 9.2: kesilmiş faturayı sağlayıcıda iptal eder; belge havuza döner. */
export function cancelEArchiveInvoice(documentId: number, reason: string | null) {
  return http(`/api/e-archive-invoices/${documentId}/cancel`, { method: 'POST', body: JSON.stringify({ reason }) });
}

export function listEArchiveCredentials() {
  return http<EArchiveCredential[]>('/api/e-archive-invoices/credentials');
}

export function saveEArchiveCredential(body: unknown) {
  return http('/api/e-archive-invoices/credentials', { method: 'PUT', body: JSON.stringify(body) });
}

export type PartyCardImportRow = {
  rowNumber: number;
  code?: string | null;
  name: string;
  isValid: boolean;
  errors: string[];
};

export type PartyCardImportResult = {
  imported: boolean;
  validCount: number;
  errorCount: number;
  rows: PartyCardImportRow[];
};

export async function downloadPartyTemplate(resource: PartyResource) {
  const response = await fetch(`/api/${resource}/import-template`, { credentials: 'include' });
  if (!response.ok) throw new Error('Şablon indirilemedi.');
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = resource === 'Customers' ? 'musteri-karti-aktarim-sablonu.xlsx' : 'tedarikci-karti-aktarim-sablonu.xlsx';
  link.click();
  URL.revokeObjectURL(url);
}

export function importPartyCards(resource: PartyResource, file: File, dryRun: boolean) {
  const body = new FormData();
  body.append('file', file);
  return http<PartyCardImportResult>(`/api/${resource}/import?dryRun=${dryRun}`, { method: 'POST', body });
}

export type PartyTransactionParty = 'Customer' | 'Supplier';

export type PartyTransaction = {
  key: string;
  transactionDate: string;
  party: PartyTransactionParty;
  partyId: number;
  partyCode: string;
  partyName: string;
  category: string;
  documentNo?: string | null;
  paymentMethod?: PaymentMethod | null;
  debit: number;
  credit: number;
  note?: string | null;
};

export function listPartyTransactions(filter: { dateFrom: string; dateTo: string; party?: PartyTransactionParty }) {
  const params = new URLSearchParams({ dateFrom: filter.dateFrom, dateTo: filter.dateTo });
  if (filter.party) params.set('party', filter.party);
  return http<PartyTransaction[]>(`/api/PartyTransactions?${params.toString()}`);
}

/** Kasa kartı (Sprint 5.1): nakit veya şirket kredi kartı, kategori 100.01, yalnız TL. */
export type CashAccount = {
  id: number;
  code: string;
  name: string;
  accountType: CashAccountType;
  accountCategory: string;
  description: string | null;
  isActive: boolean;
  /** Hareket görmüş kasa: tip değişmez, kart silinmez. */
  isLocked: boolean;
  /** İşlenmiş finans fişi satırlarının borç − alacak toplamı. */
  balance: number;
};

export type CashAccountForm = { nextCode: string; accountCategory: string };

export type CashAccountInput = {
  /** Yeni kartta boş; kod kasa kartı serisinden gelir. */
  code: string | null;
  name: string;
  accountType: CashAccountType | null;
  description: string | null;
  isActive: boolean;
};

export function listCashAccounts() {
  return http<CashAccount[]>('/api/CashAccounts');
}

export function getCashAccountForm() {
  return http<CashAccountForm>('/api/CashAccounts/form');
}

export function createCashAccount(input: CashAccountInput) {
  return http<CashAccount>('/api/CashAccounts', { method: 'POST', body: JSON.stringify(input) });
}

export function updateCashAccount(id: number, input: CashAccountInput) {
  return http<CashAccount>(`/api/CashAccounts/${id}`, { method: 'PUT', body: JSON.stringify(input) });
}

export function deleteCashAccount(id: number) {
  return http<void>(`/api/CashAccounts/${id}`, { method: 'DELETE' });
}

/** Banka hesabı kategorisi (örn. 102.01 Vadesiz). Liste banka hesabı formundan gelir. */
export type CardCategory = { id: number; code: string; name: string };

/** Banka tanımı: banka kurumu (ad, SWIFT). Hesaplar buna bağlanır. */
export type Bank = {
  id: number;
  code: string;
  name: string;
  /** İsteğe bağlı; girilirse geçerli BIC. */
  swiftCode: string | null;
  isActive: boolean;
  accountCount: number;
  /** Hesabı olan banka silinemez. */
  isLocked: boolean;
};

export type BankForm = { nextCode: string };

export type BankInput = {
  /** Yeni kartta boş; kod banka kartı serisinden gelir. */
  code: string | null;
  name: string;
  swiftCode: string | null;
  isActive: boolean;
};

export function listBanks() {
  return http<Bank[]>('/api/Banks');
}

export function getBankForm() {
  return http<BankForm>('/api/Banks/form');
}

export type ImportBanksResult = { imported: number; updated: number; skipped: number };

/** Başlangıç banka listesini ekler; kayıtlı olanlara dokunmaz. */
export function importDefaultBanks() {
  return http<ImportBanksResult>('/api/Banks/import-defaults', { method: 'POST' });
}

export function createBank(input: BankInput) {
  return http<Bank>('/api/Banks', { method: 'POST', body: JSON.stringify(input) });
}

export function updateBank(id: number, input: BankInput) {
  return http<Bank>(`/api/Banks/${id}`, { method: 'PUT', body: JSON.stringify(input) });
}

export function deleteBank(id: number) {
  return http<void>(`/api/Banks/${id}`, { method: 'DELETE' });
}

/** Banka hesabı: vadesiz, vadeli veya kredili mevduat; bir banka kartına bağlı, IBAN firma içinde tekil. */
export type BankAccount = {
  id: number;
  code: string;
  name: string;
  bankId: number;
  bankName: string;
  swiftCode: string | null;
  branchName: string | null;
  iban: string;
  accountType: BankAccountType;
  maturityDate: string | null;
  overdraftLimit: number | null;
  cardCategoryId: number | null;
  categoryCode: string | null;
  categoryName: string | null;
  isEDocument: boolean;
  description: string | null;
  isActive: boolean;
  /** Hareket görmüş hesap: tip, IBAN ve banka değişmez, hesap silinmez. */
  isLocked: boolean;
  /** İşlenmiş finans fişi satırlarının borç − alacak toplamı. */
  balance: number;
};

export type BankOption = {
  id: number;
  name: string;
  swiftCode: string | null;
};

/** Hesap kategorisi seçeneği ve bu kategoride açılacak hesabın kodu. */
export type AccountCategoryOption = CardCategory & { nextAccountCode: string };

export type BankAccountForm = {
  banks: BankOption[];
  categories: AccountCategoryOption[];
  /** Yeni hesapta ön seçili kategori (102.01); kullanıcı boşaltabilir. */
  defaultCategoryId: number | null;
  /** Kategori boşsa üretilecek kod. */
  uncategorizedNextCode: string;
};

export type BankAccountInput = {
  /** Yeni hesapta boş; kod bankanın kategorisinden üretilir. */
  code: string | null;
  name: string;
  bankId: number | null;
  cardCategoryId: number | null;
  branchName: string | null;
  iban: string;
  accountType: BankAccountType | null;
  maturityDate: string | null;
  overdraftLimit: number | null;
  isEDocument: boolean;
  description: string | null;
  isActive: boolean;
};

export function listBankAccounts() {
  return http<BankAccount[]>('/api/BankAccounts');
}

export function getBankAccountForm() {
  return http<BankAccountForm>('/api/BankAccounts/form');
}

export function createBankAccount(input: BankAccountInput) {
  return http<BankAccount>('/api/BankAccounts', { method: 'POST', body: JSON.stringify(input) });
}

export function updateBankAccount(id: number, input: BankAccountInput) {
  return http<BankAccount>(`/api/BankAccounts/${id}`, { method: 'PUT', body: JSON.stringify(input) });
}

export function deleteBankAccount(id: number) {
  return http<void>(`/api/BankAccounts/${id}`, { method: 'DELETE' });
}

/** Masraf kartı (gider, kategori 770): yalnız masraf fişinde seçilir; alış KDV oranı satıra ön değer gelir. */
export type ExpenseCard = {
  id: number;
  code: string;
  name: string;
  accountCategory: string;
  purchaseVatRate: number;
  description: string | null;
  isActive: boolean;
  /** Masraf fişinde kullanılmış kart silinmez. */
  isLocked: boolean;
};

export type ExpenseCardForm = { nextCode: string; accountCategory: string; vatRates: number[] };

export type ExpenseCardInput = {
  /** Yeni kartta boş; kod masraf kartı serisinden gelir. */
  code: string | null;
  name: string;
  purchaseVatRate: number;
  description: string | null;
  isActive: boolean;
};

export function listExpenseCards() {
  return http<ExpenseCard[]>('/api/ExpenseCards');
}

export function getExpenseCardForm() {
  return http<ExpenseCardForm>('/api/ExpenseCards/form');
}

export function createExpenseCard(body: ExpenseCardInput) {
  return http<ExpenseCard>('/api/ExpenseCards', { method: 'POST', body: JSON.stringify(body) });
}

export function updateExpenseCard(id: number, body: ExpenseCardInput) {
  return http<ExpenseCard>(`/api/ExpenseCards/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteExpenseCard(id: number) {
  return http<void>(`/api/ExpenseCards/${id}`, { method: 'DELETE' });
}

/** Finans fişi listesi satırı: tahsilat, tediye, havale, virman, cari devir, masraf. */
export type FinanceDocumentListItem = {
  id: number;
  documentType: FinanceDocumentType;
  documentNo: string;
  documentDate: string;
  description: string | null;
  status: DocumentStatus;
  headerAccountName: string | null;
  lineCount: number;
  totalDebit: number;
  totalCredit: number;
};

export type FinanceDocumentLine = {
  accountKind: FinanceAccountKind;
  accountId: number;
  accountCode: string;
  accountName: string;
  isHeader: boolean;
  debit: number;
  credit: number;
  vatRate: number | null;
  vatAmount: number | null;
  note: string | null;
};

export type FinanceDocumentDetail = {
  id: number;
  documentType: FinanceDocumentType;
  documentNo: string;
  documentDate: string;
  description: string | null;
  status: DocumentStatus;
  lines: FinanceDocumentLine[];
};

export type FinanceDocumentLineInput = {
  accountKind: FinanceAccountKind;
  accountId: number;
  side: FinanceSide;
  amount: number;
  isHeader: boolean;
  note: string | null;
  /** Yalnız masraf satırında; boşsa kartın alış KDV'si gelir. */
  vatRate: number | null;
};

export type FinanceDocumentInput = {
  documentType: FinanceDocumentType;
  documentDate: string;
  description: string | null;
  lines: FinanceDocumentLineInput[];
};

export function listFinanceDocuments(documentType?: FinanceDocumentType) {
  const query = documentType ? `?documentType=${documentType}` : '';
  return http<FinanceDocumentListItem[]>(`/api/FinanceDocuments${query}`);
}

export function getFinanceDocument(id: number) {
  return http<FinanceDocumentDetail>(`/api/FinanceDocuments/${id}`);
}

export function createFinanceDocument(body: FinanceDocumentInput) {
  return http<number>('/api/FinanceDocuments', { method: 'POST', body: JSON.stringify(body) });
}

export function updateFinanceDocument(id: number, body: FinanceDocumentInput) {
  return http<number>(`/api/FinanceDocuments/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function postFinanceDocument(id: number) {
  return http<void>(`/api/FinanceDocuments/${id}/post`, { method: 'POST' });
}

export function deleteFinanceDocument(id: number) {
  return http<void>(`/api/FinanceDocuments/${id}`, { method: 'DELETE' });
}

export type FinanceImportResource = 'ExpenseCards' | 'FinanceDocuments';

export type FinanceImportRow = {
  rowNumber: number;
  label: string;
  isValid: boolean;
  errors: string[];
};

export type FinanceImportResult = {
  imported: boolean;
  validCount: number;
  errorCount: number;
  created: string[];
  rows: FinanceImportRow[];
};

const financeTemplateNames: Record<FinanceImportResource, string> = {
  ExpenseCards: 'masraf-karti-aktarim-sablonu.xlsx',
  FinanceDocuments: 'finans-fisi-aktarim-sablonu.xlsx',
};

export async function downloadFinanceTemplate(resource: FinanceImportResource) {
  const response = await fetch(`/api/${resource}/import-template`, { credentials: 'include' });
  if (!response.ok) throw new Error('Şablon indirilemedi.');
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = financeTemplateNames[resource];
  link.click();
  URL.revokeObjectURL(url);
}

export function importFinanceFile(resource: FinanceImportResource, file: File, dryRun: boolean) {
  const body = new FormData();
  body.append('file', file);
  return http<FinanceImportResult>(`/api/${resource}/import?dryRun=${dryRun}`, { method: 'POST', body });
}
