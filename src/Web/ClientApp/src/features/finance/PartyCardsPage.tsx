import { type FormEvent, type ReactNode, useEffect, useState } from 'react';
import {
  CButton,
  CFormCheck,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Eye, HandCoins, KeyRound, Pencil, Plus, ScrollText, Trash2, Truck, Users, WalletCards } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import type { CustomerLedgerEntryType, PartyKind, PaymentMethod, SupplierLedgerEntryType } from '../../shared/api/enums';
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
  type LedgerItem,
  type PartyListItem,
  type PartyResource,
  type SupplierDetail,
  collectFromCustomer,
  deleteCustomer,
  deleteSupplier,
  getCustomer,
  getPartyForm,
  getSupplier,
  listParties,
  paySupplier,
  recordOpeningBalance,
  recordSupplierOpeningBalance,
  saveCustomerDealer,
  saveParty,
  updateCustomer,
  updateSupplier,
} from './api/financeApi';

type PartyDetail = Omit<SupplierDetail, 'entries'> & {
  entries: LedgerItem<CustomerLedgerEntryType | SupplierLedgerEntryType>[];
  phone?: string | null;
  creditLimit?: number;
  note?: string | null;
  isB2BDealer?: boolean;
  dealerLoginCode?: string | null;
  hasDealerPassword?: boolean;
};

type PartyDraft = {
  code: string;
  name: string;
  partyKind: PartyKind;
  invoiceCity: string;
  invoiceDistrict: string;
  invoiceAddress: string;
  isActive: boolean;
  phone: string;
  creditLimit: string;
  note: string;
  isDealer: boolean;
  dealerCode: string;
  dealerPassword: string;
};

const blankDraft: PartyDraft = {
  code: '',
  name: '',
  partyKind: 'Company',
  invoiceCity: '',
  invoiceDistrict: '',
  invoiceAddress: '',
  isActive: true,
  phone: '',
  creditLimit: '0',
  note: '',
  isDealer: false,
  dealerCode: '',
  dealerPassword: '',
};

type StatusFilter = 'all' | 'active' | 'passive';
const isStatusFilter = oneOf<StatusFilter>('all', 'active', 'passive');

type MoneyDialog = { kind: 'collect' | 'opening'; party: { id: number; name: string; balance: number } };

const entryLabels: Record<CustomerLedgerEntryType | SupplierLedgerEntryType, string> = {
  CreditSale: 'Veresiye satış',
  Collection: 'Tahsilat',
  ReturnCredit: 'İade',
  OpeningBalance: 'Devir borç',
  PurchasePayable: 'Alım borcu',
  Payment: 'Ödeme',
};

const methodLabels: Partial<Record<PaymentMethod, string>> = {
  Cash: 'Nakit',
  Card: 'Kart',
};

function money(value?: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function draftFrom(detail: PartyDetail): PartyDraft {
  return {
    code: detail.code,
    name: detail.name,
    partyKind: detail.partyKind || 'Company',
    invoiceCity: detail.invoiceCity || '',
    invoiceDistrict: detail.invoiceDistrict || '',
    invoiceAddress: detail.invoiceAddress || '',
    isActive: detail.isActive !== false,
    phone: detail.phone || '',
    creditLimit: String(detail.creditLimit ?? 0),
    note: detail.note || '',
    isDealer: Boolean(detail.isB2BDealer),
    dealerCode: detail.dealerLoginCode || '',
    dealerPassword: '',
  };
}

function matches(row: PartyListItem, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.phone ?? ''].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

function Field({ id, label, children }: { id: string; label: string; children: ReactNode }) {
  return (
    <div>
      <CFormLabel htmlFor={id}>{label}</CFormLabel>
      {children}
    </div>
  );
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
  const [draft, setDraft] = useState<PartyDraft>(blankDraft);
  const [dialog, setDialog] = useState<MoneyDialog | null>(null);
  const [amount, setAmount] = useState('');
  const [method, setMethod] = useState<PaymentMethod>('Cash');
  const [dialogNote, setDialogNote] = useState('');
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

  const patch = (next: Partial<PartyDraft>) => setDraft(current => ({ ...current, ...next }));

  const openNew = async () => {
    setError('');
    setMessage('');
    setFormError('');
    try {
      const form = await getPartyForm(resource);
      setDraft({ ...blankDraft, code: form.nextCode });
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
    const identity = {
      partyKind: draft.partyKind,
      invoiceCity: draft.invoiceCity,
      invoiceDistrict: draft.invoiceDistrict,
      invoiceAddress: draft.invoiceAddress,
    };
    try {
      if (editor === 'new') {
        const body = isCustomer
          ? {
              name: draft.name,
              phone: draft.phone,
              creditLimit: Number(draft.creditLimit || 0),
              note: draft.note,
              isB2BDealer: draft.isDealer,
              dealerLoginCode: draft.dealerCode,
              dealerPassword: draft.dealerPassword,
              ...identity,
            }
          : { name: draft.name, ...identity };
        await saveParty(resource, body);
        setMessage('Kart kaydedildi.');
        close();
      } else {
        if (isCustomer) {
          await updateCustomer(editor.id, {
            code: draft.code,
            name: draft.name,
            phone: draft.phone,
            creditLimit: Number(draft.creditLimit || 0),
            note: draft.note,
            isActive: draft.isActive,
            ...identity,
          });
          const dealerChanged = draft.isDealer !== Boolean(editor.isB2BDealer)
            || (draft.isDealer && (draft.dealerCode !== (editor.dealerLoginCode || '') || draft.dealerPassword !== ''));
          if (dealerChanged) {
            await saveCustomerDealer(editor.id, {
              isB2BDealer: draft.isDealer,
              dealerLoginCode: draft.dealerCode,
              dealerPassword: draft.dealerPassword,
            });
          }
        } else {
          await updateSupplier(editor.id, { code: draft.code, name: draft.name, isActive: draft.isActive, ...identity });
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

  const openDialog = (kind: MoneyDialog['kind'], party: MoneyDialog['party']) => {
    setAmount('');
    setMethod('Cash');
    setDialogNote('');
    setDialogError('');
    setDialog({ kind, party });
  };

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
        const body = { amount: Number(amount), paymentMethod: method, note: dialogNote };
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

  const columns: ErpListColumn<PartyListItem>[] = [
    { key: 'code', label: 'Kod', locked: true, render: row => <span className="tasko-code-link">{row.code}</span> },
    { key: 'name', label: 'Ad', locked: true, render: row => <strong>{row.name}</strong> },
    ...(isCustomer
      ? [
          { key: 'phone', label: 'Telefon', render: (row: PartyListItem) => row.phone || '—' },
          {
            key: 'creditLimit',
            label: 'Kredi Limiti',
            align: 'end' as const,
            defaultHidden: true,
            render: (row: PartyListItem) => (Number(row.creditLimit) > 0 ? `${money(row.creditLimit)} TL` : '—'),
          },
        ]
      : []),
    {
      key: 'status',
      label: 'Durum',
      render: row => (row.isActive === false
        ? <ErpStatusBadge tone="secondary" label="Pasif" />
        : <ErpStatusBadge tone="success" label="Aktif" />),
    },
    { key: 'balance', label: 'Güncel Borç', align: 'end', render: row => `${money(row.balance)} TL` },
  ];

  const visibleRows = rows
    .filter(row => statusFilter === 'all' || (statusFilter === 'active' ? row.isActive !== false : row.isActive === false))
    .filter(row => matches(row, search.trim()));

  const activeFilters: ErpActiveFilterChip[] = statusFilter === 'all'
    ? []
    : [{ key: 'status', label: `Durum: ${statusFilter === 'active' ? 'Aktif' : 'Pasif'}`, onRemove: resetStatusFilter }];

  const payLabel = isCustomer ? 'Borçtan Düş' : 'Öde';
  const existing = editor !== null && editor !== 'new' ? editor : null;
  const showList = editor === null || formDisplayMode === 'drawer';

  const generalTab = (
    <div className="d-flex flex-column gap-3">
      <Field id="party-card-code" label="Kod">
        <CFormInput
          id="party-card-code"
          size="sm"
          value={draft.code}
          readOnly={editor === 'new' || Boolean(existing?.codeLocked)}
          onChange={event => patch({ code: event.target.value })}
        />
      </Field>
      {existing?.codeLocked && <small className="text-body-secondary">Hareket görmüş kartın kodu kilitli. Kart yalnız pasife alınabilir.</small>}
      <Field id="party-card-name" label="Ad">
        <CFormInput id="party-card-name" size="sm" maxLength={200} required value={draft.name} onChange={event => patch({ name: event.target.value })} />
      </Field>
      <Field id="party-card-kind" label="Kişi veya şirket">
        <CFormSelect id="party-card-kind" size="sm" value={draft.partyKind} onChange={event => patch({ partyKind: event.target.value === 'Person' ? 'Person' : 'Company' })}>
          <option value="Person">Kişi</option>
          <option value="Company">Şirket</option>
        </CFormSelect>
      </Field>
      <div className="row g-3">
        <div className="col-sm-6">
          <Field id="party-card-city" label="İl">
            <CFormInput id="party-card-city" size="sm" maxLength={80} value={draft.invoiceCity} onChange={event => patch({ invoiceCity: event.target.value })} />
          </Field>
        </div>
        <div className="col-sm-6">
          <Field id="party-card-district" label="İlçe">
            <CFormInput id="party-card-district" size="sm" maxLength={80} value={draft.invoiceDistrict} onChange={event => patch({ invoiceDistrict: event.target.value })} />
          </Field>
        </div>
      </div>
      <Field id="party-card-address" label="Fatura adresi">
        <CFormInput id="party-card-address" size="sm" maxLength={500} value={draft.invoiceAddress} onChange={event => patch({ invoiceAddress: event.target.value })} />
      </Field>
      {existing && (
        <CFormCheck id="party-card-active" label="Aktif" checked={draft.isActive} onChange={event => patch({ isActive: event.target.checked })} />
      )}
    </div>
  );

  const detailTab = isCustomer ? (
    <div className="d-flex flex-column gap-3">
      <Field id="customer-phone" label="Telefon">
        <CFormInput id="customer-phone" size="sm" maxLength={32} value={draft.phone} onChange={event => patch({ phone: event.target.value })} />
      </Field>
      <Field id="customer-credit-limit" label="Kredi limiti (TL)">
        <CFormInput id="customer-credit-limit" size="sm" type="number" min="0" step="0.01" value={draft.creditLimit} onChange={event => patch({ creditLimit: event.target.value })} />
      </Field>
      <small className="text-body-secondary">Limit 0 ise veresiye sınırı uygulanmaz. Bayi açık hesabı limiti aşamaz.</small>
      <Field id="customer-note" label="Not">
        <CFormInput id="customer-note" size="sm" maxLength={500} value={draft.note} onChange={event => patch({ note: event.target.value })} />
      </Field>
      <CFormCheck id="customer-dealer" label="B2B bayi yetkisi" checked={draft.isDealer} onChange={event => patch({ isDealer: event.target.checked })} />
      {draft.isDealer && (
        <div className="row g-3">
          <div className="col-sm-6">
            <Field id="customer-dealer-code" label="Bayi giriş kodu">
              <CFormInput id="customer-dealer-code" size="sm" maxLength={50} required value={draft.dealerCode} onChange={event => patch({ dealerCode: event.target.value })} />
            </Field>
          </div>
          <div className="col-sm-6">
            <Field id="customer-dealer-password" label="Bayi şifresi">
              <CFormInput
                id="customer-dealer-password"
                size="sm"
                type="password"
                autoComplete="new-password"
                minLength={6}
                required={editor === 'new' || !existing?.hasDealerPassword}
                placeholder={existing?.hasDealerPassword ? 'Kayıtlı, değiştirmek için yazın' : 'En az 6 karakter'}
                value={draft.dealerPassword}
                onChange={event => patch({ dealerPassword: event.target.value })}
              />
            </Field>
          </div>
        </div>
      )}
    </div>
  ) : undefined;

  const statementTab = existing ? (
    <div className="table-responsive">
      <CTable small hover className="mb-0" id={isCustomer ? 'customer-statement' : 'supplier-statement'}>
        <CTableHead>
          <CTableRow>
            <CTableHeaderCell>Tarih</CTableHeaderCell>
            <CTableHeaderCell>İşlem</CTableHeaderCell>
            <CTableHeaderCell>Belge</CTableHeaderCell>
            <CTableHeaderCell className="text-end">Tutar</CTableHeaderCell>
            <CTableHeaderCell>Ödeme</CTableHeaderCell>
            <CTableHeaderCell>Not</CTableHeaderCell>
          </CTableRow>
        </CTableHead>
        <CTableBody>
          {existing.entries.length === 0 && (
            <CTableRow>
              <CTableDataCell colSpan={6} className="text-body-secondary">Ekstre boş.</CTableDataCell>
            </CTableRow>
          )}
          {existing.entries.map(entry => (
            <CTableRow key={entry.id}>
              <CTableDataCell>{new Date(entry.transactionDate).toLocaleDateString('tr-TR')}</CTableDataCell>
              <CTableDataCell>{entryLabels[entry.entryType] ?? entry.entryType}</CTableDataCell>
              <CTableDataCell>{entry.documentNo || '—'}</CTableDataCell>
              <CTableDataCell className="text-end">{money(entry.amount)} TL</CTableDataCell>
              <CTableDataCell>{(entry.paymentMethod && methodLabels[entry.paymentMethod]) || '—'}</CTableDataCell>
              <CTableDataCell>{entry.note || '—'}</CTableDataCell>
            </CTableRow>
          ))}
        </CTableBody>
      </CTable>
    </div>
  ) : null;

  const tabs: ErpFormTab[] = [
    { key: 'general', label: 'Genel Bilgiler', content: generalTab },
    ...(detailTab ? [{ key: 'detail', label: 'Detay Bilgiler', content: detailTab }] : []),
    ...(statementTab ? [{ key: 'statement', label: 'Ekstre', icon: <ScrollText size={15} aria-hidden="true" />, content: statementTab }] : []),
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
          storageKey={`parties.${resource}`}
          tableId="party-card-list"
          searchId="party-card-search"
          icon={<Icon size={20} strokeWidth={2.1} />}
          title={title}
          subtitle={isCustomer ? 'Veresiye müşteri ve B2B bayi kartları, borç ve tahsilat' : 'Tedarikçi kartları, alım borcu ve ödemeler'}
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder={isCustomer ? 'Kod, ad veya telefon ara...' : 'Kod veya ad ara...'}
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
            <CButton id="party-card-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni {noun}</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          onRowClick={row => openDetail(row.id)}
          emptyText="Kayıt yok."
          rowActions={row => [
            { key: 'view', label: 'İncele', icon: <Eye size={14} aria-hidden="true" />, onClick: () => openDetail(row.id, 'statement') },
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openDetail(row.id) },
            { type: 'divider', key: 'div-1' },
            { key: 'pay', label: payLabel, icon: <HandCoins size={14} aria-hidden="true" />, onClick: () => openDialog('collect', row) },
            { key: 'opening', label: 'Devir Borç Ekle', icon: <WalletCards size={14} aria-hidden="true" />, onClick: () => openDialog('opening', row) },
            ...(isCustomer
              ? [{ key: 'dealer', label: 'Bayi Girişi', icon: <KeyRound size={14} aria-hidden="true" />, onClick: () => openDetail(row.id, 'detail') }]
              : []),
            { type: 'divider', key: 'div-2' },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        icon={<Icon size={18} aria-hidden="true" />}
        breadcrumb={['Finans Yönetimi', title]}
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
              <CFormSelect id="party-money-method" size="sm" value={method} onChange={event => setMethod(event.target.value === 'Card' ? 'Card' : 'Cash')}>
                <option value="Cash">Nakit</option>
                <option value="Card">Kart</option>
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
