import { useEffect, useState, type FormEvent } from 'react';
import { CBadge, CButton, CCol, CFormInput, CFormLabel, CFormSelect, CFormSwitch, CFormTextarea, CRow } from '@coreui/react';
import { Pencil, Plus, Trash2 } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import {
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import type { BankAccountType } from '../../shared/api/enums';
import {
  type BankAccount,
  type BankAccountInput,
  createBankAccount,
  deleteBankAccount,
  getBankAccountForm,
  listBankAccounts,
  updateBankAccount,
} from './api/financeApi';

const typeLabels: Record<BankAccountType, string> = {
  Checking: 'Vadesiz',
  Savings: 'Vadeli',
  Credit: 'Kredi',
};

const blank: BankAccountInput = {
  code: null,
  name: '',
  bankName: '',
  branchName: null,
  iban: '',
  accountType: null,
  isEDocument: false,
  description: null,
  isActive: true,
};

function matches(row: BankAccount, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.bankName, row.iban].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function BankAccountsPage() {
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<BankAccount[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | BankAccount | null>(null);
  const [draft, setDraft] = useState<BankAccountInput>(blank);
  const [nextCode, setNextCode] = useState('');
  const [category, setCategory] = useState('102.01');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listBankAccounts().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const openNew = async () => {
    setDraft(blank);
    setFormError('');
    setMessage('');
    setNextCode('');
    setEditor('new');
    try {
      const form = await getBankAccountForm();
      setNextCode(form.nextCode);
      setCategory(form.accountCategory);
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const openEdit = (row: BankAccount) => {
    setDraft({
      code: row.code,
      name: row.name,
      bankName: row.bankName,
      branchName: row.branchName,
      iban: row.iban,
      accountType: row.accountType,
      isEDocument: row.isEDocument,
      description: row.description,
      isActive: row.isActive,
    });
    setCategory(row.accountCategory);
    setFormError('');
    setMessage('');
    setEditor(row);
  };

  const close = () => {
    setEditor(null);
    setDraft(blank);
    setFormError('');
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!editor) return;
    setSaving(true);
    setFormError('');
    try {
      if (editor === 'new') {
        const created = await createBankAccount({ ...draft, code: null });
        setMessage(`${created.code} kodlu banka eklendi.`);
      } else {
        await updateBankAccount(editor.id, draft);
        setMessage('Banka güncellendi.');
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
    if (!window.confirm(`${row.code} — ${row.name} banka kartını silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteBankAccount(row.id);
      setMessage('Banka silindi.');
      if (editor !== 'new' && editor?.id === row.id) close();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<BankAccount>[] = [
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
      key: 'iban',
      label: 'IBAN',
      render: row => <span className="font-monospace">{row.iban}</span>,
      sortValue: row => row.iban,
      filter: { type: 'text', value: row => row.iban },
    },
    {
      key: 'category',
      label: 'Kategori',
      render: row => row.accountCategory,
      sortValue: row => row.accountCategory,
      filter: { type: 'text', value: row => row.accountCategory },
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

  const extraActions: ErpFormExtraAction[] = editor && editor !== 'new'
    ? [
        {
          key: 'delete',
          label: 'Bankayı Sil',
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
          title="Banka Kartları"
          subtitle="Vadesiz banka hesapları (kategori 102.01, TL)"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kod, hesap adı, banka veya IBAN ara..."
          onSearchChange={setSearch}
          headerActions={(
            <CButton id="bank-account-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Banka</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="banka-kartlari"
          emptyText="Banka kartı bulunamadı."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openEdit(row) },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        breadcrumb={['Finans Yönetimi', 'Finans Kartları', 'Banka Kartları']}
        title={editor === 'new' ? 'Yeni Banka' : editor?.name ?? 'Banka'}
        subtitle={editor === 'new' ? 'Kod banka kartı serisinden otomatik gelir.' : 'Banka hesabı bilgilerini güncelleyin.'}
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
              <CFormLabel htmlFor="bank-account-code">Banka Kodu</CFormLabel>
              <CFormInput
                id="bank-account-code"
                size="sm"
                maxLength={32}
                required={editor !== 'new'}
                disabled={editor === 'new'}
                value={editor === 'new' ? nextCode : draft.code ?? ''}
                onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-category">Kategori</CFormLabel>
              <CFormInput id="bank-account-category" size="sm" disabled value={category} />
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
              <CFormLabel htmlFor="bank-account-bank">Banka Adı</CFormLabel>
              <CFormInput
                id="bank-account-bank"
                size="sm"
                maxLength={120}
                required
                value={draft.bankName}
                onChange={event => setDraft(current => ({ ...current, bankName: event.target.value }))}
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
              {locked && <div className="form-text">Hareket görmüş bankanın IBAN'ı değiştirilemez.</div>}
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
                <option value="Checking">{typeLabels.Checking}</option>
              </CFormSelect>
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-account-currency">Para Birimi</CFormLabel>
              <CFormInput id="bank-account-currency" size="sm" disabled value="TL" />
            </CCol>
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
              Hareket görmüş bankanın tipi ve IBAN'ı değiştirilemez; banka silinemez. Bağlı hareketler silinince kilit açılır.
            </p>
          </div>
        )}
      />
    </>
  );
}
