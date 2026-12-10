import { useEffect, useState, type FormEvent } from 'react';
import { CBadge, CCol, CButton, CFormInput, CFormLabel, CFormSelect, CFormSwitch, CFormTextarea, CRow } from '@coreui/react';
import { FileSpreadsheet, Pencil, Plus, Trash2 } from 'lucide-react';
import { FinanceImportModal } from './components/FinanceImportModal';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import {
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import {
  type ExpenseCard,
  type ExpenseCardInput,
  createExpenseCard,
  deleteExpenseCard,
  getExpenseCardForm,
  listExpenseCards,
  updateExpenseCard,
} from './api/financeApi';

const defaultVatRates = [0, 1, 10, 20];

const blank: ExpenseCardInput = { code: null, name: '', purchaseVatRate: 20, description: null, isActive: true };

function matches(row: ExpenseCard, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.description ?? ''].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function ExpenseCardsPage() {
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<ExpenseCard[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | ExpenseCard | null>(null);
  const [draft, setDraft] = useState<ExpenseCardInput>(blank);
  const [nextCode, setNextCode] = useState('');
  const [category, setCategory] = useState('770');
  const [vatRates, setVatRates] = useState<number[]>(defaultVatRates);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const [importOpen, setImportOpen] = useState(false);
  const load = () => listExpenseCards().then(setRows).catch(reason => setError(errorText(reason)));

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
      const form = await getExpenseCardForm();
      setNextCode(form.nextCode);
      setCategory(form.accountCategory);
      setVatRates(form.vatRates);
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const openEdit = (row: ExpenseCard) => {
    setDraft({ code: row.code, name: row.name, purchaseVatRate: row.purchaseVatRate, description: row.description, isActive: row.isActive });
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
        const created = await createExpenseCard({ ...draft, code: null });
        setMessage(`${created.code} kodlu masraf kartı eklendi.`);
      } else {
        await updateExpenseCard(editor.id, draft);
        setMessage('Masraf kartı güncellendi.');
      }
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const remove = async (row: ExpenseCard) => {
    if (!window.confirm(`${row.code} — ${row.name} masraf kartını silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteExpenseCard(row.id);
      setMessage('Masraf kartı silindi.');
      if (editor !== 'new' && editor?.id === row.id) close();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<ExpenseCard>[] = [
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
      key: 'vat',
      label: 'Alış KDV',
      align: 'end',
      render: row => `%${row.purchaseVatRate}`,
      sortValue: row => row.purchaseVatRate,
    },
    {
      key: 'category',
      label: 'Kategori',
      render: row => row.accountCategory,
      sortValue: row => row.accountCategory,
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
          label: 'Kartı Sil',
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
          storageKey="expense-cards"
          tableId="expense-card-list"
          searchId="expense-card-search"
          icon={null}
          title="Masraf Kartları"
          subtitle="Kira, elektrik, kargo gibi giderler; yalnız masraf fişinde seçilir"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Masraf kodu veya adı ara..."
          onSearchChange={setSearch}
          headerActions={(
            <>
              <CButton id="expense-card-import" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setImportOpen(true)}>
                <FileSpreadsheet size={14} aria-hidden="true" />
                <span>Excel'den Aktar</span>
              </CButton>
              <CButton id="expense-card-new" type="button" size="sm" color="primary" onClick={openNew}>
                <Plus size={14} aria-hidden="true" />
                <span>Yeni Masraf Kartı</span>
              </CButton>
            </>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="masraf-kartlari"
          emptyText="Masraf kartı bulunamadı."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openEdit(row) },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        breadcrumb={['Finans Yönetimi', 'Finans Kartları', 'Masraf Kartları']}
        title={editor === 'new' ? 'Yeni Masraf Kartı' : editor?.name ?? 'Masraf Kartı'}
        subtitle={editor === 'new' ? 'Kod masraf kartı serisinden otomatik gelir.' : 'Masraf kartı bilgilerini güncelleyin.'}
        codeBadge={editor && editor !== 'new' ? editor.code : undefined}
        formId="expense-card-form"
        saveButtonId="expense-card-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        extraActions={extraActions}
        generalTab={(
          <CRow className="g-3">
            <CCol md={6}>
              <CFormLabel htmlFor="expense-card-code">Masraf Kodu</CFormLabel>
              <CFormInput
                id="expense-card-code"
                size="sm"
                maxLength={32}
                required={editor !== 'new'}
                disabled={editor === 'new'}
                value={editor === 'new' ? nextCode : draft.code ?? ''}
                onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="expense-card-category">Kategori</CFormLabel>
              <CFormInput id="expense-card-category" size="sm" disabled value={category} />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="expense-card-name">Masraf Adı</CFormLabel>
              <CFormInput
                id="expense-card-name"
                size="sm"
                maxLength={200}
                required
                value={draft.name}
                onChange={event => setDraft(current => ({ ...current, name: event.target.value }))}
              />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="expense-card-vat">Alış KDV Oranı</CFormLabel>
              <CFormSelect
                id="expense-card-vat"
                size="sm"
                value={String(draft.purchaseVatRate)}
                onChange={event => setDraft(current => ({ ...current, purchaseVatRate: Number(event.target.value) }))}
              >
                {vatRates.map(rate => <option key={rate} value={rate}>%{rate}</option>)}
              </CFormSelect>
            </CCol>
            <CCol md={6} className="d-flex align-items-end">
              <CFormSwitch
                id="expense-card-active"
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
              <CFormLabel htmlFor="expense-card-description">Açıklama</CFormLabel>
              <CFormTextarea
                id="expense-card-description"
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
              Masraf kartı miktar takibi yapmaz. Masraf fişinde tutar KDV dahil girilir; alış KDV oranı satıra ön değer gelir.
              Masraf fişinde kullanılmış kart silinemez; kartı pasife alabilirsiniz.
            </p>
          </div>
        )}
      />
      {importOpen && (
        <FinanceImportModal
          resource="ExpenseCards"
          onClose={() => setImportOpen(false)}
          onImported={result => {
            setMessage(`${result.created.length} masraf kartı Excel'den aktarıldı.`);
            load();
          }}
        />
      )}
    </>
  );
}
