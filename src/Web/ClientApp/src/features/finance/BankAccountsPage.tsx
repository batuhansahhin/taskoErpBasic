import { useEffect, useState, type FormEvent } from 'react';
import { CBadge, CButton, CCol, CFormInput, CFormLabel, CFormSelect, CFormSwitch, CFormTextarea, CRow } from '@coreui/react';
import { Landmark, Pencil, Plus, Trash2 } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { AdornedSelect } from '../../shared/components/AdornedSelect';
import { EntityLookupModal, categoryLookupColumns } from '../../shared/components/EntityLookupModal';
import {
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import type { BankAccountType } from '../../shared/api/enums';
import {
  type AccountCategoryOption,
  type BankAccount,
  type BankAccountInput,
  type BankOption,
  createBankAccount,
  deleteBankAccount,
  getBankAccountForm,
  listBankAccounts,
  updateBankAccount,
} from './api/financeApi';

const typeLabels: Record<BankAccountType, string> = {
  Checking: 'Vadesiz',
  Savings: 'Vadeli',
  Credit: 'Kredili Mevduat',
};

const blank: BankAccountInput = {
  code: null,
  name: '',
  bankId: null,
  cardCategoryId: null,
  branchName: null,
  iban: '',
  accountType: null,
  maturityDate: null,
  overdraftLimit: null,
  isEDocument: false,
  description: null,
  isActive: true,
};

function matches(row: BankAccount, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.bankName, row.swiftCode ?? '', row.iban]
    .some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function BankAccountsPage() {
  const { formDisplayMode } = useUiPreferences();
  const navigate = useNavigate();
  const [rows, setRows] = useState<BankAccount[]>([]);
  const [banks, setBanks] = useState<BankOption[]>([]);
  const [categories, setCategories] = useState<AccountCategoryOption[]>([]);
  const [uncategorizedNextCode, setUncategorizedNextCode] = useState('');
  const [categoryLookup, setCategoryLookup] = useState(false);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | BankAccount | null>(null);
  const [draft, setDraft] = useState<BankAccountInput>(blank);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listBankAccounts().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const loadForm = async () => {
    try {
      const form = await getBankAccountForm();
      setBanks(form.banks);
      setCategories(form.categories);
      setUncategorizedNextCode(form.uncategorizedNextCode);
      return form;
    } catch (reason) {
      setFormError(errorText(reason));
      return null;
    }
  };

  const openNew = async () => {
    setDraft(blank);
    setFormError('');
    setMessage('');
    setEditor('new');
    const form = await loadForm();
    if (form) setDraft(current => ({ ...current, cardCategoryId: form.defaultCategoryId }));
  };

  const openEdit = async (row: BankAccount) => {
    setDraft({
      code: row.code,
      name: row.name,
      bankId: row.bankId,
      cardCategoryId: row.cardCategoryId,
      branchName: row.branchName,
      iban: row.iban,
      accountType: row.accountType,
      maturityDate: row.maturityDate,
      overdraftLimit: row.overdraftLimit,
      isEDocument: row.isEDocument,
      description: row.description,
      isActive: row.isActive,
    });
    setFormError('');
    setMessage('');
    setEditor(row);
    await loadForm();
  };

  const close = () => {
    setEditor(null);
    setDraft(blank);
    setFormError('');
    setCategoryLookup(false);
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!editor) return;
    setSaving(true);
    setFormError('');
    try {
      if (editor === 'new') {
        const created = await createBankAccount({ ...draft, code: null });
        setMessage(`${created.code} kodlu hesap eklendi.`);
      } else {
        await updateBankAccount(editor.id, draft);
        setMessage('Banka hesabı güncellendi.');
      }
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const remove = async (row: BankAccount) => {
    if (!window.confirm(`${row.code} — ${row.name} banka hesabını silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteBankAccount(row.id);
      setMessage('Banka hesabı silindi.');
      if (editor !== 'new' && editor?.id === row.id) close();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<BankAccount>[] = [
    {
      key: 'code',
      label: 'Hesap Kodu',
      locked: true,
      render: row => <span className="tasko-code-link">{row.code}</span>,
      sortValue: row => row.code,
      filter: { type: 'text', value: row => row.code },
    },
    {
      key: 'name',
      label: 'Hesap Adı',
      locked: true,
      render: row => <strong>{row.name}</strong>,
      sortValue: row => row.name,
      filter: { type: 'text', value: row => row.name },
    },
    {
      key: 'bank',
      label: 'Banka',
      render: row => row.bankName,
      sortValue: row => row.bankName,
      filter: { type: 'text', value: row => row.bankName },
    },
    {
      key: 'swift',
      label: 'SWIFT',
      render: row => (row.swiftCode ? <span className="font-monospace">{row.swiftCode}</span> : '—'),
      sortValue: row => row.swiftCode ?? '',
    },
    {
      key: 'category',
      label: 'Kategori',
      render: row => (row.categoryCode ? `${row.categoryCode} — ${row.categoryName ?? ''}` : '—'),
      sortValue: row => row.categoryCode ?? '',
      filter: { type: 'text', value: row => `${row.categoryCode ?? ''} ${row.categoryName ?? ''}` },
    },
    {
      key: 'iban',
      label: 'IBAN',
      render: row => <span className="font-monospace">{row.iban}</span>,
      sortValue: row => row.iban,
      filter: { type: 'text', value: row => row.iban },
    },
    {
      key: 'type',
      label: 'Hesap Tipi',
      render: row => typeLabels[row.accountType],
      sortValue: row => typeLabels[row.accountType],
      filter: { type: 'text', value: row => typeLabels[row.accountType] },
    },
    {
      key: 'balance',
      label: 'Bakiye (TL)',
      align: 'end',
      render: row => (
        <span className={row.balance < 0 ? 'text-danger' : undefined}>
          {row.balance.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
        </span>
      ),
      sortValue: row => row.balance,
      exportValue: row => row.balance,
    },
    {
      key: 'status',
      label: 'Durum',
      render: row => (
        <CBadge color={row.isActive ? 'success' : 'secondary'}>{row.isActive ? 'Aktif' : 'Pasif'}</CBadge>
      ),
      sortValue: row => (row.isActive ? 'Aktif' : 'Pasif'),
      filter: { type: 'text', value: row => (row.isActive ? 'Aktif' : 'Pasif') },
    },
  ];

  const visibleRows = rows.filter(row => matches(row, search.trim()));
  const showList = editor === null || formDisplayMode === 'drawer';
  const locked = editor !== null && editor !== 'new' && editor.isLocked;

  // Düzenlenen hesabın bankası pasifse aktif liste onu içermez; seçili kalsın diye eklenir.
  const options: BankOption[] = editor !== null && editor !== 'new' && !banks.some(item => item.id === editor.bankId)
    ? [...banks, { id: editor.bankId, name: editor.bankName, swiftCode: editor.swiftCode }]
    : banks;
  const selectedBank = options.find(item => item.id === draft.bankId);
  const selectedCategory = categories.find(item => item.id === draft.cardCategoryId);
  const codeValue = editor === 'new'
    ? selectedCategory?.nextAccountCode ?? uncategorizedNextCode
    : draft.code ?? '';
  const changeCategory = (value: string) =>
    setDraft(current => ({ ...current, cardCategoryId: value === '' ? null : Number(value) }));

  const extraActions: ErpFormExtraAction[] = editor && editor !== 'new'
    ? [
        {
          key: 'delete',
          label: 'Hesabı Sil',
          icon: <Trash2 size={14} aria-hidden="true" />,
          danger: true,
          onClick: () => remove(editor),
        },
      ]
    : [];

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="bank-accounts"
          tableId="bank-account-list"
          searchId="bank-account-search"
          icon={null}
          title="Banka Hesapları"
          subtitle="Vadesiz, vadeli ve kredili mevduat hesapları"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kod, hesap adı, banka, SWIFT veya IBAN ara..."
          onSearchChange={setSearch}
          headerActions={(
            <>
              <CButton
                id="bank-account-banks"
                type="button"
                size="sm"
                color="secondary"
                variant="outline"
                onClick={() => navigate(panelPath('/finans/banka-kartlari'))}
              >
                <Landmark size={14} aria-hidden="true" />
                <span>Banka Tanımları</span>
              </CButton>
              <CButton id="bank-account-new" type="button" size="sm" color="primary" onClick={openNew}>
                <Plus size={14} aria-hidden="true" />
                <span>Yeni Hesap</span>
              </CButton>
            </>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="banka-hesaplari"
          emptyText="Banka hesabı bulunamadı."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openEdit(row) },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        breadcrumb={['Finans Yönetimi', 'Finans Kartları', 'Banka Hesapları']}
        title={editor === 'new' ? 'Yeni Banka Hesabı' : editor?.name ?? 'Banka Hesabı'}
        subtitle={editor === 'new' ? 'Hesap kodu seçilen kategoriden otomatik gelir.' : 'Banka hesabı bilgilerini güncelleyin.'}
        codeBadge={editor && editor !== 'new' ? editor.code : undefined}
        formId="bank-account-form"
        saveButtonId="bank-account-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        extraActions={extraActions}
        generalTab={(
          <CRow className="g-3">
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-bank">Banka</CFormLabel>
              <CFormSelect
                id="bank-account-bank"
                size="sm"
                required
                disabled={locked}
                value={draft.bankId === null ? '' : String(draft.bankId)}
                onChange={event => setDraft(current => ({
                  ...current,
                  bankId: event.target.value === '' ? null : Number(event.target.value),
                }))}
              >
                <option value="">Seçiniz</option>
                {options.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
              </CFormSelect>
              {options.length === 0 && (
                <div className="form-text">Önce Temel Veriler & Ayarlar → Banka Tanımları ekranından banka ekleyin.</div>
              )}
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-swift">SWIFT / BIC</CFormLabel>
              <CFormInput id="bank-account-swift" size="sm" disabled value={selectedBank?.swiftCode ?? ''} />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-category">Kategori</CFormLabel>
              <AdornedSelect
                id="bank-account-category"
                value={draft.cardCategoryId === null ? '' : String(draft.cardCategoryId)}
                onChange={changeCategory}
                onBrowse={() => setCategoryLookup(true)}
                browseLabel="Kategori Seç"
              >
                <option value="">Kategorisiz</option>
                {categories.map(item => (
                  <option key={item.id} value={item.id}>{item.code} — {item.name}</option>
                ))}
              </AdornedSelect>
              {categoryLookup && (
                <EntityLookupModal
                  title="Kategori Seçiniz"
                  dialogId="bank-account-category-picker"
                  rows={categories}
                  columns={categoryLookupColumns}
                  rowKey={row => row.id}
                  searchText={row => `${row.code} ${row.name}`}
                  onClose={() => setCategoryLookup(false)}
                  onConfirm={row => { changeCategory(String(row.id)); setCategoryLookup(false); }}
                />
              )}
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-code">Hesap Kodu</CFormLabel>
              <CFormInput
                id="bank-account-code"
                size="sm"
                maxLength={32}
                required={editor !== 'new'}
                disabled={editor === 'new'}
                value={codeValue}
                onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-name">Hesap Adı</CFormLabel>
              <CFormInput
                id="bank-account-name"
                size="sm"
                maxLength={200}
                required
                value={draft.name}
                onChange={event => setDraft(current => ({ ...current, name: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-iban">IBAN</CFormLabel>
              <CFormInput
                id="bank-account-iban"
                size="sm"
                maxLength={34}
                required
                disabled={locked}
                placeholder="TR00 0000 0000 0000 0000 0000 00"
                value={draft.iban}
                onChange={event => setDraft(current => ({ ...current, iban: event.target.value }))}
              />
              {locked && <div className="form-text">Hareket görmüş hesabın IBAN, tip ve bankası değiştirilemez.</div>}
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-type">Hesap Tipi</CFormLabel>
              <CFormSelect
                id="bank-account-type"
                size="sm"
                required
                disabled={locked}
                value={draft.accountType ?? ''}
                onChange={event => setDraft(current => ({
                  ...current,
                  accountType: event.target.value === '' ? null : (event.target.value as BankAccountType),
                }))}
              >
                <option value="">Seçiniz</option>
                {(Object.keys(typeLabels) as BankAccountType[]).map(type => (
                  <option key={type} value={type}>{typeLabels[type]}</option>
                ))}
              </CFormSelect>
            </CCol>
            {draft.accountType === 'Savings' && (
              <CCol md={6}>
                <CFormLabel htmlFor="bank-account-maturity">Vade Bitiş Tarihi</CFormLabel>
                <CFormInput
                  id="bank-account-maturity"
                  size="sm"
                  type="date"
                  value={draft.maturityDate ?? ''}
                  onChange={event => setDraft(current => ({
                    ...current,
                    maturityDate: event.target.value === '' ? null : event.target.value,
                  }))}
                />
              </CCol>
            )}
            {draft.accountType === 'Credit' && (
              <CCol md={6}>
                <CFormLabel htmlFor="bank-account-limit">Kredili Mevduat Limiti (TL)</CFormLabel>
                <CFormInput
                  id="bank-account-limit"
                  size="sm"
                  type="number"
                  min={0}
                  step="0.01"
                  required
                  value={draft.overdraftLimit ?? ''}
                  onChange={event => setDraft(current => ({
                    ...current,
                    overdraftLimit: event.target.value === '' ? null : Number(event.target.value),
                  }))}
                />
              </CCol>
            )}
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-branch">Şube</CFormLabel>
              <CFormInput
                id="bank-account-branch"
                size="sm"
                maxLength={120}
                value={draft.branchName ?? ''}
                onChange={event => setDraft(current => ({
                  ...current,
                  branchName: event.target.value === '' ? null : event.target.value,
                }))}
              />
            </CCol>
            <CCol md={6} className="d-flex align-items-end gap-4">
              <CFormSwitch
                id="bank-account-edocument"
                label="E-Belgede banka bilgisi"
                checked={draft.isEDocument}
                onChange={event => setDraft(current => ({ ...current, isEDocument: event.target.checked }))}
              />
              <CFormSwitch
                id="bank-account-active"
                label="Aktif"
                checked={draft.isActive}
                onChange={event => setDraft(current => ({ ...current, isActive: event.target.checked }))}
              />
            </CCol>
          </CRow>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-3">
            <div>
              <CFormLabel htmlFor="bank-account-description">Açıklama</CFormLabel>
              <CFormTextarea
                id="bank-account-description"
                rows={3}
                maxLength={500}
                value={draft.description ?? ''}
                onChange={event => setDraft(current => ({
                  ...current,
                  description: event.target.value === '' ? null : event.target.value,
                }))}
              />
            </div>
            <p className="small text-body-secondary mb-0">
              Hesap kodu seçilen kategorinin koduna göre üretilir (örn. 102.01-0001); kategori boşsa 102.01 sırası kullanılır. Hareket görmüş hesabın tipi, IBAN'ı ve
              bankası değiştirilemez; hesap silinemez. Bağlı hareketler silinince kilit açılır.
            </p>
          </div>
        )}
      />
    </>
  );
}
