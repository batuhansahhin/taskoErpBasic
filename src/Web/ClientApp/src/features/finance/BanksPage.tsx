import { useEffect, useState, type FormEvent } from 'react';
import { CBadge, CButton, CCol, CFormInput, CFormLabel, CFormSwitch, CRow } from '@coreui/react';
import { Download, Pencil, Plus, Trash2 } from 'lucide-react';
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
import {
  type Bank,
  type BankInput,
  type CardCategory,
  createBank,
  deleteBank,
  getBankForm,
  importDefaultBanks,
  listBanks,
  updateBank,
} from './api/financeApi';

const blank: BankInput = {
  code: null,
  name: '',
  swiftCode: null,
  cardCategoryId: null,
  isActive: true,
};

function matches(row: Bank, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.swiftCode ?? '', row.categoryCode, row.categoryName]
    .some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function BanksPage() {
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<Bank[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | Bank | null>(null);
  const [draft, setDraft] = useState<BankInput>(blank);
  const [nextCode, setNextCode] = useState('');
  const [categories, setCategories] = useState<CardCategory[]>([]);
  const [categoryLookup, setCategoryLookup] = useState(false);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listBanks().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const loadForm = async () => {
    const form = await getBankForm();
    setNextCode(form.nextCode);
    setCategories(form.categories);
    return form;
  };

  const openNew = async () => {
    setDraft(blank);
    setFormError('');
    setMessage('');
    setNextCode('');
    setEditor('new');
    try {
      const form = await loadForm();
      setDraft(current => ({ ...current, cardCategoryId: form.defaultCategoryId }));
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const openEdit = async (row: Bank) => {
    setDraft({
      code: row.code,
      name: row.name,
      swiftCode: row.swiftCode,
      cardCategoryId: row.cardCategoryId,
      isActive: row.isActive,
    });
    setFormError('');
    setMessage('');
    setEditor(row);
    try {
      await loadForm();
    } catch (reason) {
      setFormError(errorText(reason));
    }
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
        const created = await createBank({ ...draft, code: null });
        setMessage(`${created.code} kodlu banka kartı eklendi.`);
      } else {
        await updateBank(editor.id, draft);
        setMessage('Banka kartı güncellendi.');
      }
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const importDefaults = async () => {
    setError('');
    setMessage('');
    try {
      const result = await importDefaultBanks();
      setMessage(`${result.imported} banka eklendi, ${result.skipped} banka zaten kayıtlıydı. SWIFT kodu boş olanları kartlardan girebilirsiniz.`);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const remove = async (row: Bank) => {
    if (!window.confirm(`${row.code} — ${row.name} banka kartını silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteBank(row.id);
      setMessage('Banka kartı silindi.');
      if (editor !== 'new' && editor?.id === row.id) close();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<Bank>[] = [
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
      label: 'Banka Adı',
      locked: true,
      render: row => <strong>{row.name}</strong>,
      sortValue: row => row.name,
      filter: { type: 'text', value: row => row.name },
    },
    {
      key: 'swift',
      label: 'SWIFT',
      render: row => (row.swiftCode ? <span className="font-monospace">{row.swiftCode}</span> : '—'),
      sortValue: row => row.swiftCode ?? '',
      filter: { type: 'text', value: row => row.swiftCode ?? '' },
    },
    {
      key: 'category',
      label: 'Kategori',
      render: row => `${row.categoryCode} — ${row.categoryName}`,
      sortValue: row => row.categoryCode,
      filter: { type: 'text', value: row => `${row.categoryCode} ${row.categoryName}` },
    },
    {
      key: 'accounts',
      label: 'Hesap',
      render: row => row.accountCount,
      sortValue: row => row.accountCount,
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

  const changeCategory = (value: string) =>
    setDraft(current => ({ ...current, cardCategoryId: value === '' ? null : Number(value) }));

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="banks"
          tableId="bank-list"
          searchId="bank-search"
          icon={null}
          title="Banka Kartları"
          subtitle="Bankalar, SWIFT kodları ve kategorileri; hesaplar Banka Hesapları'ndan açılır"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kod, banka adı, SWIFT veya kategori ara..."
          onSearchChange={setSearch}
          headerActions={(
            <>
              <CButton id="bank-import" type="button" size="sm" color="secondary" variant="outline" onClick={importDefaults}>
                <Download size={14} aria-hidden="true" />
                <span>Bankaları İçe Aktar</span>
              </CButton>
              <CButton id="bank-new" type="button" size="sm" color="primary" onClick={openNew}>
                <Plus size={14} aria-hidden="true" />
                <span>Yeni Banka</span>
              </CButton>
            </>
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
        subtitle={editor === 'new' ? 'Kod banka kartı serisinden otomatik gelir.' : 'Banka kartı bilgilerini güncelleyin.'}
        codeBadge={editor && editor !== 'new' ? editor.code : undefined}
        formId="bank-form"
        saveButtonId="bank-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        extraActions={extraActions}
        generalTab={(
          <CRow className="g-3">
            <CCol md={6}>
              <CFormLabel htmlFor="bank-code">Banka Kodu</CFormLabel>
              <CFormInput
                id="bank-code"
                size="sm"
                maxLength={32}
                required={editor !== 'new'}
                disabled={editor === 'new'}
                value={editor === 'new' ? nextCode : draft.code ?? ''}
                onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-category">Kategori</CFormLabel>
              <AdornedSelect
                id="bank-category"
                value={draft.cardCategoryId === null ? '' : String(draft.cardCategoryId)}
                required
                onChange={changeCategory}
                onBrowse={() => setCategoryLookup(true)}
                browseLabel="Kategori Seç"
              >
                <option value="">Seçiniz</option>
                {categories.map(item => (
                  <option key={item.id} value={item.id}>{item.code} — {item.name}</option>
                ))}
              </AdornedSelect>
              {categoryLookup && (
                <EntityLookupModal
                  title="Kategori Seçiniz"
                  dialogId="bank-category-picker"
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
              <CFormLabel htmlFor="bank-name">Banka Adı</CFormLabel>
              <CFormInput
                id="bank-name"
                size="sm"
                maxLength={120}
                required
                value={draft.name}
                onChange={event => setDraft(current => ({ ...current, name: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="bank-swift">SWIFT / BIC Kodu</CFormLabel>
              <CFormInput
                id="bank-swift"
                size="sm"
                maxLength={11}
                placeholder="TGBATRIS (isteğe bağlı)"
                value={draft.swiftCode ?? ''}
                onChange={event => setDraft(current => ({
                  ...current,
                  swiftCode: event.target.value === '' ? null : event.target.value.toUpperCase(),
                }))}
              />
            </CCol>
            <CCol md={6} className="d-flex align-items-end">
              <CFormSwitch
                id="bank-active"
                label="Aktif"
                checked={draft.isActive}
                onChange={event => setDraft(current => ({ ...current, isActive: event.target.checked }))}
              />
            </CCol>
          </CRow>
        )}
        detailTab={(
          <p className="small text-body-secondary mb-0">
            Banka hesapları (IBAN, hesap tipi) Banka Hesapları ekranından bu karta bağlanarak açılır. Hesap kodu bankanın
            kategori koduna göre üretilir. Hesabı olan banka kartı silinemez; pasife alınır.
          </p>
        )}
      />
    </>
  );
}
