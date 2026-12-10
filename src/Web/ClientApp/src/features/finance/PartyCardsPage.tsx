import { type FormEvent, useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  CButton,
  CFormInput,
  CFormLabel,
  CFormSelect,
} from '@coreui/react';
import { Banknote, BarChart3, Contact, Eye, FilePlus2, FileSpreadsheet, FileText, HandCoins, MapPin, Pencil, Plus, Trash2, Truck, Users, WalletCards } from 'lucide-react';
import { panelPath } from '../../app/surfaces';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import type { CustomerLedgerEntryType, FinanceDocumentType, PaymentMethod, SupplierLedgerEntryType } from '../../shared/api/enums';
import {
  ErpFormShell,
  ErpListView,
  ErpQuickModal,
  ErpStatusBadge,
  type ErpActiveFilterChip,
  type ErpFormExtraAction,
  type ErpFormTab,
  type ErpListColumn,
} from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import {
  AddressesSection,
  BankSection,
  ContactsSection,
  Field,
  IdentitySection,
  NotesSection,
  type PartyCardDraft,
  TermsSection,
} from './components/PartyCardSections';
import { PartyCardImportModal } from './components/PartyCardImportModal';
import { PartySummaryReportSection } from './components/PartySummaryReportSection';
import {
  type CustomerDetail,
  type LedgerItem,
  type PartyCardFields,
  type PartyListItem,
  type PartyResource,
  type SupplierDetail,
  type BankAccount,
  type CashAccount,
  collectFromCustomer,
  deleteCustomer,
  deleteSupplier,
  getCustomer,
  getPartyForm,
  getSupplier,
  listBankAccounts,
  listCashAccounts,
  listParties,
  paySupplier,
  recordOpeningBalance,
  recordSupplierOpeningBalance,
  saveParty,
  updateCustomer,
  updateSupplier,
} from './api/financeApi';

type PartyDetail = Omit<SupplierDetail, 'entries'> & Partial<Pick<CustomerDetail, 'creditLimit' | 'riskLimitAction' | 'isBlacklisted' | 'openOrderTotal'>> & {
  entries: LedgerItem<CustomerLedgerEntryType | SupplierLedgerEntryType>[];
};

function blankDraft(isCustomer: boolean, code: string): PartyCardDraft {
  return {
    code,
    accountCategory: isCustomer ? '120.01' : '320.01',
    accountType: isCustomer ? 'Alıcı' : 'Satıcı',
    partyKind: 'Company',
    title: '',
    firstName: '',
    lastName: '',
    taxOffice: '',
    taxNumber: '',
    sector: '',
    usedOnInvoice: true,
    onlineReconciliation: false,
    isEInvoiceTaxpayer: false,
    isEDespatchTaxpayer: false,
    isActive: true,
    paymentTermDays: '0',
    defaultPaymentMethod: '',
    discountRate: '0',
    vatExempt: false,
    note: '',
    addresses: [],
    contacts: [],
    contactPersons: [],
    bankAccounts: [],
    infoNotes: [],
    contracts: [],
    creditLimit: '0',
    riskLimitAction: 'Warn',
    isBlacklisted: false,
  };
}

type StatusFilter = 'all' | 'active' | 'passive';
const isStatusFilter = oneOf<StatusFilter>('all', 'active', 'passive');

type MoneyDialog = { kind: 'collect' | 'opening'; party: { id: number; name: string; balance: number } };

function money(value?: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function draftFrom(detail: PartyDetail): PartyCardDraft {
  return {
    code: detail.code,
    accountCategory: detail.accountCategory,
    accountType: detail.accountType || '',
    partyKind: detail.partyKind || 'Company',
    title: detail.title || (detail.partyKind === 'Person' ? '' : detail.name),
    firstName: detail.firstName || '',
    lastName: detail.lastName || '',
    taxOffice: detail.taxOffice || '',
    taxNumber: detail.taxNumber || '',
    sector: detail.sector || '',
    usedOnInvoice: detail.usedOnInvoice,
    onlineReconciliation: detail.onlineReconciliation,
    isEInvoiceTaxpayer: detail.isEInvoiceTaxpayer,
    isEDespatchTaxpayer: detail.isEDespatchTaxpayer,
    isActive: detail.isActive !== false,
    paymentTermDays: String(detail.paymentTermDays ?? 0),
    defaultPaymentMethod: detail.defaultPaymentMethod ?? '',
    discountRate: String(detail.discountRate ?? 0),
    vatExempt: Boolean(detail.vatExempt),
    note: detail.note || '',
    addresses: detail.addresses ?? [],
    contacts: detail.contacts ?? [],
    contactPersons: detail.contactPersons ?? [],
    bankAccounts: detail.bankAccounts ?? [],
    infoNotes: detail.infoNotes ?? [],
    contracts: detail.contracts ?? [],
    creditLimit: String(detail.creditLimit ?? 0),
    riskLimitAction: detail.riskLimitAction ?? 'Warn',
    isBlacklisted: Boolean(detail.isBlacklisted),
  };
}

function cardFields(draft: PartyCardDraft): PartyCardFields {
  const isPerson = draft.partyKind === 'Person';
  return {
    name: isPerson ? `${draft.firstName} ${draft.lastName}`.trim() : draft.title,
    partyKind: draft.partyKind,
    accountCategory: draft.accountCategory,
    accountType: draft.accountType || null,
    title: isPerson ? null : draft.title,
    firstName: isPerson ? draft.firstName : null,
    lastName: isPerson ? draft.lastName : null,
    taxOffice: draft.taxOffice,
    taxNumber: draft.taxNumber,
    sector: draft.sector || null,
    usedOnInvoice: draft.usedOnInvoice,
    onlineReconciliation: draft.onlineReconciliation,
    isEInvoiceTaxpayer: draft.isEInvoiceTaxpayer,
    isEDespatchTaxpayer: draft.isEDespatchTaxpayer,
    paymentTermDays: Number(draft.paymentTermDays || 0),
    defaultPaymentMethod: draft.defaultPaymentMethod || null,
    discountRate: Number(draft.discountRate || 0),
    vatExempt: draft.vatExempt,
    note: draft.note,
    addresses: draft.addresses,
    contacts: draft.contacts,
    contactPersons: draft.contactPersons,
    bankAccounts: draft.bankAccounts,
    infoNotes: draft.infoNotes,
    contracts: draft.contracts,
  };
}

function matches(row: PartyListItem, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.phone ?? '', row.taxNumber ?? '', row.accountCategory].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function PartyCardsPage({ title, resource }: { title: string; resource: PartyResource }) {
  const isCustomer = resource === 'Customers';
  const noun = isCustomer ? 'Müşteri' : 'Tedarikçi';
  const { formDisplayMode } = useUiPreferences();
  const [statusFilter, setStatusFilter, resetStatusFilter] = usePreference<StatusFilter>(`filters.parties.${resource}.status`, 'all', isStatusFilter);
  const [rows, setRows] = useState<PartyListItem[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | PartyDetail | null>(null);
  const [tab, setTab] = useState('general');
  const [draft, setDraft] = useState<PartyCardDraft>(() => blankDraft(isCustomer, ''));
  const [dialog, setDialog] = useState<MoneyDialog | null>(null);
  const [importOpen, setImportOpen] = useState(false);
  const [amount, setAmount] = useState('');
  const [method, setMethod] = useState<PaymentMethod>('Cash');
  const [dialogNote, setDialogNote] = useState('');
  /** Tahsilat/ödemenin kasası veya bankası: "cash:3" ya da "bank:5". */
  const [accountKey, setAccountKey] = useState('');
  const [moneyAccounts, setMoneyAccounts] = useState<{ cash: CashAccount[]; bank: BankAccount[] }>({ cash: [], bank: [] });
  const navigate = useNavigate();
  const [dialogError, setDialogError] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const list = await listParties(resource);
    setRows(list);
    return list;
  };

  const fetchDetail = async (id: number): Promise<PartyDetail> => (isCustomer ? getCustomer(id) : getSupplier(id));

  useEffect(() => {
    setEditor(null);
    setDialog(null);
    setSearch('');
    load().catch(reason => setError(errorText(reason)));
  }, [resource]);

  // Cari Hareket Listesi'nden "Cari Kartı Aç": ?kart=<id> kartı Özet & Raporlar sekmesinde açar.
  const [searchParams, setSearchParams] = useSearchParams();
  const linkedCardId = Number(searchParams.get('kart'));
  useEffect(() => {
    if (!Number.isInteger(linkedCardId) || linkedCardId <= 0) return;
    setSearchParams(current => {
      const next = new URLSearchParams(current);
      next.delete('kart');
      return next;
    }, { replace: true });
    void openDetail(linkedCardId, 'statement');
  }, [linkedCardId, resource]);

  const patch = (next: Partial<PartyCardDraft>) => setDraft(current => ({ ...current, ...next }));

  const openNew = async () => {
    setError('');
    setMessage('');
    setFormError('');
    try {
      const form = await getPartyForm(resource);
      setDraft(blankDraft(isCustomer, form.nextCode));
      setTab('general');
      setEditor('new');
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const openDetail = async (id: number, startTab = 'general') => {
    setError('');
    setMessage('');
    setFormError('');
    try {
      const detail = await fetchDetail(id);
      setDraft(draftFrom(detail));
      setTab(startTab);
      setEditor(detail);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const close = () => {
    setEditor(null);
    setFormError('');
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!editor) return;
    setSaving(true);
    setFormError('');
    setMessage('');
    const fields = cardFields(draft);
    try {
      if (editor === 'new') {
        const body = isCustomer
          ? {
              ...fields,
              creditLimit: Number(draft.creditLimit || 0),
              riskLimitAction: draft.riskLimitAction,
              isBlacklisted: draft.isBlacklisted,
            }
          : fields;
        await saveParty(resource, body);
        setMessage('Kart kaydedildi.');
        close();
      } else {
        if (isCustomer) {
          await updateCustomer(editor.id, {
            ...fields,
            code: draft.code,
            creditLimit: Number(draft.creditLimit || 0),
            riskLimitAction: draft.riskLimitAction,
            isBlacklisted: draft.isBlacklisted,
            isActive: draft.isActive,
          });
        } else {
          await updateSupplier(editor.id, { ...fields, code: draft.code, isActive: draft.isActive });
        }
        const detail = await fetchDetail(editor.id);
        setEditor(detail);
        setDraft(draftFrom(detail));
        setMessage(draft.isActive ? 'Kart kaydedildi.' : 'Kart pasife alındı.');
      }
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const remove = async (party: { id: number; code: string; name: string }) => {
    if (!window.confirm(`${party.code} — ${party.name} kartını silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      if (isCustomer) await deleteCustomer(party.id);
      else await deleteSupplier(party.id);
      if (editor !== null && editor !== 'new' && editor.id === party.id) close();
      setMessage('Kart silindi.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const defaultAccountKey = (nextMethod: PaymentMethod, accounts: { cash: CashAccount[]; bank: BankAccount[] }) => {
    // Müşteri kartla öderse para bankaya girer; tedarikçiye kartla ödeme şirket kredi kartı kasasından veya bankadan çıkar.
    if (nextMethod === 'Card') {
      const companyCard = accounts.cash.find(item => item.accountType === 'CompanyCreditCard');
      if (!isCustomer && companyCard) return `cash:${companyCard.id}`;
      if (accounts.bank[0]) return `bank:${accounts.bank[0].id}`;
    }
    const cash = accounts.cash.find(item => item.accountType === 'Cash') ?? accounts.cash[0];
    return cash ? `cash:${cash.id}` : accounts.bank[0] ? `bank:${accounts.bank[0].id}` : '';
  };

  const openDialog = async (kind: MoneyDialog['kind'], party: MoneyDialog['party']) => {
    setAmount('');
    setMethod('Cash');
    setDialogNote('');
    setDialogError('');
    setAccountKey('');
    setDialog({ kind, party });
    if (kind !== 'collect') return;
    try {
      const [cash, bank] = await Promise.all([listCashAccounts(), listBankAccounts()]);
      const accounts = { cash: cash.filter(item => item.isActive), bank: bank.filter(item => item.isActive) };
      setMoneyAccounts(accounts);
      setAccountKey(defaultAccountKey('Cash', accounts));
    } catch (reason) {
      setDialogError(errorText(reason));
    }
  };

  const changeMethod = (nextMethod: PaymentMethod) => {
    setMethod(nextMethod);
    setAccountKey(defaultAccountKey(nextMethod, moneyAccounts));
  };

  const partyParam = isCustomer ? 'musteri' : 'tedarikci';

  /** Cari seçili yeni finans fişi: Finans Fişleri ekranı ?yeni=Tip&musteri=Id kısayolunu okur. */
  const openFinanceDocument = (partyId: number, type: FinanceDocumentType) => {
    navigate(`${panelPath('/finans/fisler')}?yeni=${type}&${partyParam}=${partyId}`);
  };

  const openExtract = (partyId: number) => {
    navigate(`${panelPath('/raporlar/cari')}?${partyParam}=${partyId}`);
  };

  /** Müşteride tahsilat, tedarikçide tediye önce gelir. */
  const financeShortcuts: { type: FinanceDocumentType; label: string }[] = isCustomer
    ? [
        { type: 'Collection', label: 'Tahsilat Fişi Aç' },
        { type: 'Payment', label: 'Tediye Fişi Aç' },
        { type: 'IncomingTransfer', label: 'Gelen Havale Aç' },
        { type: 'OutgoingTransfer', label: 'Gönderilen Havale Aç' },
        { type: 'Virement', label: 'Virman Aç' },
      ]
    : [
        { type: 'Payment', label: 'Tediye Fişi Aç' },
        { type: 'Collection', label: 'Tahsilat Fişi Aç' },
        { type: 'OutgoingTransfer', label: 'Gönderilen Havale Aç' },
        { type: 'IncomingTransfer', label: 'Gelen Havale Aç' },
        { type: 'Virement', label: 'Virman Aç' },
      ];

  const submitDialog = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!dialog) return;
    setSaving(true);
    setDialogError('');
    setMessage('');
    const { id } = dialog.party;
    try {
      let result;
      if (dialog.kind === 'collect') {
        const [accountKind, accountId] = accountKey.split(':');
        if (!accountId) {
          setDialogError('Kasa veya banka hesabı seçin.');
          return;
        }
        const body = {
          amount: Number(amount),
          paymentMethod: method,
          note: dialogNote,
          cashAccountId: accountKind === 'cash' ? Number(accountId) : null,
          bankAccountId: accountKind === 'bank' ? Number(accountId) : null,
        };
        result = isCustomer ? await collectFromCustomer(id, body) : await paySupplier(id, body);
        setMessage(`${isCustomer ? 'Tahsilat' : 'Ödeme'} kaydedildi. Güncel borç ${money(result.balance)} TL.`);
      } else {
        const body = { amount: Number(amount), note: dialogNote };
        result = isCustomer ? await recordOpeningBalance(id, body) : await recordSupplierOpeningBalance(id, body);
        setMessage(`Devir borç eklendi. Güncel borç ${money(result.balance)} TL.`);
      }
      setDialog(null);
      await load();
      if (editor !== null && editor !== 'new' && editor.id === id) {
        const detail = await fetchDetail(id);
        setEditor(detail);
      }
    } catch (reason) {
      setDialogError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  /** Cari tarafı: müşteride pozitif bakiye borçlu (B), tedarikçide pozitif bakiye alacaklı (A). */
  const side = (row: PartyListItem): 'B' | 'A' | '' => {
    if (row.balance === 0) return '';
    return (row.balance > 0) === isCustomer ? 'B' : 'A';
  };
  const sideStatus = (row: PartyListItem) => (side(row) === 'B' ? 'Tahsil Edilecek' : side(row) === 'A' ? 'Ödenecek' : '');
  const yesNo = (value: boolean) => (value
    ? <ErpStatusBadge tone="success" label="Evet" />
    : <ErpStatusBadge tone="secondary" label="Hayır" />);
  const yesNoFilter = (read: (row: PartyListItem) => boolean) => ({
    type: 'select' as const,
    options: [{ value: 'yes', label: 'Evet' }, { value: 'no', label: 'Hayır' }],
    value: (row: PartyListItem) => (read(row) ? 'yes' : 'no'),
  });

  const columns: ErpListColumn<PartyListItem>[] = [
    {
      key: 'code',
      label: 'Kod',
      locked: true,
      render: row => <span className="tasko-code-link">{row.code}</span>,
      sortValue: row => row.code,
      filter: { type: 'text', value: row => row.code },
    },
    {
      key: 'name',
      label: 'Ad',
      locked: true,
      render: row => <strong>{row.name}</strong>,
      sortValue: row => row.name,
      filter: { type: 'text', value: row => row.name },
    },
    {
      key: 'partyKind',
      label: `${noun} Tipi`,
      render: row => (row.partyKind === 'Person' ? 'Kişi' : 'Şirket'),
      sortValue: row => row.partyKind,
      filter: { type: 'select', options: [{ value: 'Company', label: 'Şirket' }, { value: 'Person', label: 'Kişi' }], value: row => row.partyKind },
    },
    {
      key: 'category',
      label: 'Kategori Kodu',
      render: row => row.accountCategory || '—',
      sortValue: row => row.accountCategory,
      filter: { type: 'text', value: row => row.accountCategory },
    },
    {
      key: 'taxNumber',
      label: 'VKN / TCKN',
      defaultHidden: true,
      render: row => row.taxNumber || '—',
      sortValue: row => row.taxNumber,
      filter: { type: 'text', value: row => row.taxNumber },
    },
    {
      key: 'phone',
      label: 'Telefon',
      defaultHidden: true,
      render: row => row.phone || '—',
      sortValue: row => row.phone,
      filter: { type: 'text', value: row => row.phone },
    },
    {
      key: 'balance',
      label: 'Bakiye',
      align: 'end',
      render: row => `${money(Math.abs(row.balance))} TL`,
      sortValue: row => Math.abs(row.balance),
    },
    {
      key: 'side',
      label: 'B/A',
      render: row => side(row) || '—',
      sortValue: side,
      filter: { type: 'select', options: [{ value: 'B', label: 'B' }, { value: 'A', label: 'A' }], value: side },
    },
    {
      key: 'balanceStatus',
      label: 'Bakiye Durumu',
      render: row => sideStatus(row) || '—',
      sortValue: sideStatus,
      filter: {
        type: 'select',
        options: [{ value: 'Tahsil Edilecek', label: 'Tahsil Edilecek' }, { value: 'Ödenecek', label: 'Ödenecek' }],
        value: sideStatus,
      },
    },
    {
      key: 'eInvoice',
      label: 'E-Fatura',
      render: row => yesNo(row.isEInvoiceTaxpayer),
      sortValue: row => row.isEInvoiceTaxpayer,
      filter: yesNoFilter(row => row.isEInvoiceTaxpayer),
    },
    {
      key: 'eDespatch',
      label: 'E-İrsaliye',
      render: row => yesNo(row.isEDespatchTaxpayer),
      sortValue: row => row.isEDespatchTaxpayer,
      filter: yesNoFilter(row => row.isEDespatchTaxpayer),
    },
    ...(isCustomer
      ? [{
          key: 'creditLimit',
          label: 'Kredi Limiti',
          align: 'end' as const,
          defaultHidden: true,
          render: (row: PartyListItem) => (Number(row.creditLimit) > 0 ? `${money(row.creditLimit)} TL` : '—'),
          sortValue: (row: PartyListItem) => row.creditLimit ?? 0,
        }]
      : []),
    {
      key: 'status',
      label: 'Durum',
      render: row => (row.isActive
        ? <ErpStatusBadge tone="success" label="Aktif" />
        : <ErpStatusBadge tone="secondary" label="Pasif" />),
      sortValue: row => row.isActive,
      filter: { type: 'select', options: [{ value: 'active', label: 'Aktif' }, { value: 'passive', label: 'Pasif' }], value: row => (row.isActive ? 'active' : 'passive') },
    },
  ];

  const visibleRows = rows
    .filter(row => statusFilter === 'all' || (statusFilter === 'active' ? row.isActive : !row.isActive))
    .filter(row => matches(row, search.trim()));

  const activeFilters: ErpActiveFilterChip[] = statusFilter === 'all'
    ? []
    : [{ key: 'status', label: `Durum: ${statusFilter === 'active' ? 'Aktif' : 'Pasif'}`, onRemove: resetStatusFilter }];

  const payLabel = isCustomer ? 'Borçtan Düş' : 'Öde';
  const existing = editor !== null && editor !== 'new' ? editor : null;
  const showList = editor === null || formDisplayMode === 'drawer';

  const generalTab = (
    <IdentitySection
      draft={draft}
      patch={patch}
      codeReadOnly={editor === 'new' || Boolean(existing?.codeLocked)}
      codeHint={existing?.codeLocked ? 'Hareket görmüş kartın kodu kilitli. Kart yalnız pasife alınabilir.' : undefined}
      showActive={Boolean(existing)}
      kindLabel={`${noun} Tipi`}
    />
  );

  const summaryReportTab = existing ? (
    <PartySummaryReportSection
      resource={resource}
      partyId={existing.id}
      partyCode={existing.code}
      entries={existing.entries}
    />
  ) : null;

  const tabs: ErpFormTab[] = [
    { key: 'general', label: 'Genel Bilgiler', content: generalTab },
    {
      key: 'terms',
      label: 'Çalışma & Risk',
      icon: <HandCoins size={15} aria-hidden="true" />,
      content: (
        <TermsSection
          draft={draft}
          patch={patch}
          isCustomer={isCustomer}
          riskSummary={existing && isCustomer ? { balance: existing.balance, openOrderTotal: existing.openOrderTotal ?? 0 } : undefined}
        />
      ),
    },
    { key: 'addresses', label: 'Adres Bilgileri', icon: <MapPin size={15} aria-hidden="true" />, content: <AddressesSection draft={draft} patch={patch} /> },
    { key: 'contacts', label: 'İletişim & Yetkililer', icon: <Contact size={15} aria-hidden="true" />, content: <ContactsSection draft={draft} patch={patch} /> },
    { key: 'bank', label: 'Banka Bilgileri', icon: <Banknote size={15} aria-hidden="true" />, content: <BankSection draft={draft} patch={patch} /> },
    { key: 'notes', label: 'Notlar & Sözleşmeler', icon: <FileText size={15} aria-hidden="true" />, content: <NotesSection draft={draft} patch={patch} /> },
    ...(summaryReportTab ? [{ key: 'statement', label: 'Özet & Raporlar', icon: <BarChart3 size={15} aria-hidden="true" />, content: summaryReportTab }] : []),
  ];

  const extraActions: ErpFormExtraAction[] = existing
    ? [
        { key: 'pay', label: payLabel, icon: <HandCoins size={14} aria-hidden="true" />, onClick: () => openDialog('collect', existing) },
        { key: 'opening', label: 'Devir Borç Ekle', icon: <WalletCards size={14} aria-hidden="true" />, onClick: () => openDialog('opening', existing) },
        {
          key: 'delete',
          label: 'Kartı Sil',
          icon: <Trash2 size={14} aria-hidden="true" />,
          danger: true,
          disabled: existing.codeLocked,
          onClick: () => remove(existing),
        },
      ]
    : [];

  const Icon = isCustomer ? Users : Truck;

  return (
    <>
      {showList && (
        <ErpListView
          storageKey={`parties.${resource}.v2`}
          tableId="party-card-list"
          searchId="party-card-search"
          icon={<Icon size={20} strokeWidth={2.1} />}
          title={title}
          subtitle={isCustomer ? 'Müşteri tanımları, risk ve bakiye takibi' : 'Tedarikçi tanımları, alım ve ödeme takibi'}
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kod, ad, VKN/TCKN, telefon ya da kategori ara..."
          onSearchChange={setSearch}
          drawerFilters={(
            <div>
              <CFormLabel htmlFor="party-filter-status">Durum</CFormLabel>
              <CFormSelect id="party-filter-status" size="sm" value={statusFilter} onChange={event => setStatusFilter(event.target.value as StatusFilter)}>
                <option value="all">Tümü</option>
                <option value="active">Aktif</option>
                <option value="passive">Pasif</option>
              </CFormSelect>
            </div>
          )}
          activeFilters={activeFilters}
          onResetFilters={resetStatusFilter}
          headerActions={(
            <>
              <CButton id="party-card-import" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setImportOpen(true)}>
                <FileSpreadsheet size={14} aria-hidden="true" />
                <span>Excel'den Aktar</span>
              </CButton>
              <CButton id="party-card-new" type="button" size="sm" color="primary" onClick={openNew}>
                <Plus size={14} aria-hidden="true" />
                <span>Yeni {noun}</span>
              </CButton>
            </>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName={isCustomer ? 'musteriler' : 'tedarikciler'}
          emptyText="Kayıt yok."
          rowActions={row => [
            { key: 'view', label: 'İncele', icon: <Eye size={14} aria-hidden="true" />, onClick: () => openDetail(row.id, 'statement') },
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openDetail(row.id) },
            { key: 'extract', label: 'Ekstre', icon: <FileText size={14} aria-hidden="true" />, onClick: () => openExtract(row.id) },
            { type: 'divider', key: 'div-1' },
            { key: 'pay', label: payLabel, icon: <HandCoins size={14} aria-hidden="true" />, onClick: () => openDialog('collect', row) },
            ...financeShortcuts.map(shortcut => ({
              key: `finance-${shortcut.type}`,
              label: shortcut.label,
              icon: <FilePlus2 size={14} aria-hidden="true" />,
              onClick: () => openFinanceDocument(row.id, shortcut.type),
            })),
            { key: 'opening', label: 'Devir Borç Ekle', icon: <WalletCards size={14} aria-hidden="true" />, onClick: () => openDialog('opening', row) },
            { type: 'divider', key: 'div-2' },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        icon={<Icon size={18} aria-hidden="true" />}
        breadcrumb={['Finans Yönetimi', 'Finans Kartları', title]}
        title={existing ? existing.name : `Yeni ${noun}`}
        subtitle={existing ? `Güncel borç ${money(existing.balance)} TL` : `Yeni ${noun.toLocaleLowerCase('tr-TR')} kartı oluşturun.`}
        codeBadge={existing?.code}
        statusBadge={existing ? (existing.isActive ? { tone: 'success', label: 'Aktif' } : { tone: 'secondary', label: 'Pasif' }) : undefined}
        tabs={tabs}
        activeTab={tab}
        onTabChange={setTab}
        formId="party-card-form"
        saveButtonId="party-card-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        extraActions={extraActions}
      />

      {importOpen && (
        <PartyCardImportModal
          resource={resource}
          onClose={() => setImportOpen(false)}
          onImported={count => {
            setMessage(`${count} kart Excel'den aktarıldı.`);
            load().catch(reason => setError(errorText(reason)));
          }}
        />
      )}

      <ErpQuickModal
        visible={dialog !== null}
        title={dialog?.kind === 'opening' ? 'Devir Borç Ekle' : (isCustomer ? 'Borçtan Düş' : 'Tedarikçi Ödeme')}
        subtitle={dialog ? `${dialog.party.name} · Güncel borç ${money(dialog.party.balance)} TL` : undefined}
        onClose={() => setDialog(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setDialog(null)}>Vazgeç</CButton>
            <CButton type="submit" form="party-money-form" size="sm" color="primary" disabled={saving}>
              {dialog?.kind === 'opening' ? 'Devir Ekle' : payLabel}
            </CButton>
          </>
        )}
      >
        <form id="party-money-form" className="d-flex flex-column gap-3 tasko-calm-form" onSubmit={submitDialog}>
          {dialogError && <div className="alert alert-danger mb-0 py-2 small" role="alert">{dialogError}</div>}
          <Field id="party-money-amount" label="Tutar (TL)">
            <CFormInput id="party-money-amount" size="sm" type="number" min="0.01" step="0.01" required value={amount} onChange={event => setAmount(event.target.value)} />
          </Field>
          {dialog?.kind === 'collect' && (
            <Field id="party-money-method" label="Ödeme">
              <CFormSelect id="party-money-method" size="sm" value={method} onChange={event => changeMethod(event.target.value === 'Card' ? 'Card' : 'Cash')}>
                <option value="Cash">Nakit</option>
                <option value="Card">Kart</option>
              </CFormSelect>
            </Field>
          )}
          {dialog?.kind === 'collect' && (
            <Field id="party-money-account" label={isCustomer ? 'Paranın Girdiği Kasa / Banka' : 'Paranın Çıktığı Kasa / Banka'}>
              <CFormSelect id="party-money-account" size="sm" required value={accountKey} onChange={event => setAccountKey(event.target.value)}>
                <option value="">Seçiniz</option>
                {moneyAccounts.cash.length > 0 && (
                  <optgroup label="Kasalar">
                    {moneyAccounts.cash.map(item => <option key={`cash-${item.id}`} value={`cash:${item.id}`}>{item.code} — {item.name}</option>)}
                  </optgroup>
                )}
                {moneyAccounts.bank.length > 0 && (
                  <optgroup label="Banka Hesapları">
                    {moneyAccounts.bank.map(item => <option key={`bank-${item.id}`} value={`bank:${item.id}`}>{item.code} — {item.name}</option>)}
                  </optgroup>
                )}
              </CFormSelect>
            </Field>
          )}
          <Field id="party-money-note" label="Not">
            <CFormInput id="party-money-note" size="sm" maxLength={500} value={dialogNote} onChange={event => setDialogNote(event.target.value)} />
          </Field>
        </form>
      </ErpQuickModal>
    </>
  );
}
