import { useEffect, useState, type FormEvent } from 'react';
import { CBadge, CCol, CButton, CFormInput, CFormLabel, CFormSelect, CFormSwitch, CFormTextarea, CRow } from '@coreui/react';
import { Pencil, Plus, Trash2 } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import {
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import type { CashAccountType } from '../../shared/api/enums';
import {
  type CashAccount,
  type CashAccountInput,
  createCashAccount,
  deleteCashAccount,
  getCashAccountForm,
  listCashAccounts,
  updateCashAccount,
} from './api/financeApi';

const typeLabels: Record<CashAccountType, string> = {
  Cash: 'Nakit',
  CompanyCreditCard: 'Şirket Kredi Kartı',
};

const blank: CashAccountInput = { code: null, name: '', accountType: null, description: null, isActive: true };

function matches(row: CashAccount, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, typeLabels[row.accountType]].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function CashAccountsPage() {
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<CashAccount[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | CashAccount | null>(null);
  const [draft, setDraft] = useState<CashAccountInput>(blank);
  const [nextCode, setNextCode] = useState('');
  const [category, setCategory] = useState('100.01');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listCashAccounts().then(setRows).catch(reason => setError(errorText(reason)));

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
      const form = await getCashAccountForm();
      setNextCode(form.nextCode);
      setCategory(form.accountCategory);
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const openEdit = (row: CashAccount) => {
    setDraft({ code: row.code, name: row.name, accountType: row.accountType, description: row.description, isActive: row.isActive });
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
    if (!draft.accountType) {
      setFormError('Kasa tipi seçilmelidir.');
      return;
    }
    setSaving(true);
    setFormError('');
    try {
      if (editor === 'new') {
        const created = await createCashAccount({ ...draft, code: null });
        setMessage(`${created.code} kodlu kasa eklendi.`);
      } else {
        await updateCashAccount(editor.id, draft);
        setMessage('Kasa güncellendi.');
      }
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const remove = async (row: CashAccount) => {
    if (!window.confirm(`${row.code} — ${row.name} kasasını silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteCashAccount(row.id);
      setMessage('Kasa silindi.');
      if (editor !== 'new' && editor?.id === row.id) close();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<CashAccount>[] = [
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
      key: 'type',
      label: 'Kasa Tipi',
      render: row => typeLabels[row.accountType],
      sortValue: row => typeLabels[row.accountType],
      filter: { type: 'text', value: row => typeLabels[row.accountType] },
    },
    {
      key: 'category',
      label: 'Kategori',
      render: row => row.accountCategory,
      sortValue: row => row.accountCategory,
      filter: { type: 'text', value: row => row.accountCategory },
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

  const extraActions: ErpFormExtraAction[] = editor && editor !== 'new'
    ? [
        {
          key: 'delete',
          label: 'Kasayı Sil',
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
          storageKey="cash-accounts"
          tableId="cash-account-list"
          searchId="cash-account-search"
          icon={null}
          title="Kasa Kartları"
          subtitle="Nakit ve şirket kredi kartı kasaları"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kasa kodu, adı veya tipi ara..."
          onSearchChange={setSearch}
          headerActions={(
            <CButton id="cash-account-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Kasa</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="kasa-kartlari"
          emptyText="Kasa kartı bulunamadı."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openEdit(row) },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        breadcrumb={['Finans Yönetimi', 'Finans Kartları', 'Kasa Kartları']}
        title={editor === 'new' ? 'Yeni Kasa' : editor?.name ?? 'Kasa'}
        subtitle={editor === 'new' ? 'Kod kasa kartı serisinden otomatik gelir.' : 'Kasa kartı bilgilerini güncelleyin.'}
        codeBadge={editor && editor !== 'new' ? editor.code : undefined}
        formId="cash-account-form"
        saveButtonId="cash-account-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        extraActions={extraActions}
        generalTab={(
          <CRow className="g-3">
            <CCol md={6}>
              <CFormLabel htmlFor="cash-account-code">Kasa Kodu</CFormLabel>
              <CFormInput
                id="cash-account-code"
                size="sm"
                maxLength={32}
                required={editor !== 'new'}
                disabled={editor === 'new'}
                value={editor === 'new' ? nextCode : draft.code ?? ''}
                onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="cash-account-category">Kategori</CFormLabel>
              <CFormInput id="cash-account-category" size="sm" disabled value={category} />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="cash-account-name">Kasa Adı</CFormLabel>
              <CFormInput
                id="cash-account-name"
                size="sm"
                maxLength={200}
                required
                value={draft.name}
                onChange={event => setDraft(current => ({ ...current, name: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="cash-account-type">Kasa Tipi</CFormLabel>
              <CFormSelect
                id="cash-account-type"
                size="sm"
                required
                disabled={locked}
                value={draft.accountType ?? ''}
                onChange={event => setDraft(current => ({
                  ...current,
                  accountType: event.target.value === '' ? null : (event.target.value as CashAccountType),
                }))}
              >
                <option value="">Seçiniz</option>
                <option value="Cash">{typeLabels.Cash}</option>
                <option value="CompanyCreditCard">{typeLabels.CompanyCreditCard}</option>
              </CFormSelect>
              {locked && <div className="form-text">Hareket görmüş kasanın tipi değiştirilemez.</div>}
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="cash-account-currency">Para Birimi</CFormLabel>
              <CFormInput id="cash-account-currency" size="sm" disabled value="TL" />
            </CCol>
            <CCol md={6} className="d-flex align-items-end">
              <CFormSwitch
                id="cash-account-active"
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
              <CFormLabel htmlFor="cash-account-description">Açıklama</CFormLabel>
              <CFormTextarea
                id="cash-account-description"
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
              Nakit kasa nakit tahsilat ve ödemelerde, şirket kredi kartı kasası şirket kartı harcamalarında kullanılır.
              Hareket görmüş kasanın tipi değiştirilemez ve kasa silinemez; bağlı fişler silinince kilit açılır.
            </p>
          </div>
        )}
      />
    </>
  );
}
