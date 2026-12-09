import { useEffect, useState, type FormEvent } from 'react';
import { CBadge, CButton, CCol, CFormInput, CFormLabel, CFormSwitch, CRow } from '@coreui/react';
import { Download, Pencil, Plus, Trash2 } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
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
  isActive: true,
};

function matches(row: Bank, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.swiftCode ?? ''].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

/** Banka Tanımları: banka kurumları (ad, SWIFT/BIC). IBAN'lı hesaplar Banka Hesapları ekranında açılır. */
export function BanksPage() {
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<Bank[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | Bank | null>(null);
  const [draft, setDraft] = useState<BankInput>(blank);
  const [nextCode, setNextCode] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listBanks().then(setRows).catch(reason => setError(errorText(reason)));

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
      setNextCode((await getBankForm()).nextCode);
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const openEdit = (row: Bank) => {
    setDraft({ code: row.code, name: row.name, swiftCode: row.swiftCode, isActive: row.isActive });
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
        const created = await createBank({ ...draft, code: null });
        setMessage(`${created.code} kodlu banka eklendi.`);
      } else {
        await updateBank(editor.id, draft);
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

  const importDefaults = async () => {
    setError('');
    setMessage('');
    try {
      const result = await importDefaultBanks();
      setMessage(`${result.imported} banka eklendi, ${result.updated} bankanın SWIFT kodu dolduruldu, ${result.skipped} banka değişmedi.`);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const remove = async (row: Bank) => {
    if (!window.confirm(`${row.code} — ${row.name} bankasını silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteBank(row.id);
      setMessage('Banka silindi.');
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
      label: 'SWIFT / BIC',
      render: row => (row.swiftCode ? <span className="font-monospace">{row.swiftCode}</span> : '—'),
      sortValue: row => row.swiftCode ?? '',
      filter: { type: 'text', value: row => row.swiftCode ?? '' },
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

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="banks"
          tableId="bank-list"
          searchId="bank-search"
          icon={null}
          title="Banka Tanımları"
          subtitle="Banka kurum listesi ve SWIFT/BIC kodları"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kod, banka adı veya SWIFT ara..."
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
          exportFileName="banka-tanimlari"
          emptyText="Banka bulunamadı. Listeyi doldurmak için Bankaları İçe Aktar'ı kullanın."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openEdit(row) },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        breadcrumb={['Temel Veriler & Ayarlar', 'Banka Tanımları']}
        title={editor === 'new' ? 'Yeni Banka' : editor?.name ?? 'Banka'}
        subtitle={editor === 'new' ? 'Kod banka serisinden otomatik gelir.' : 'Banka bilgilerini güncelleyin.'}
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
            IBAN'lı hesaplar Banka Hesapları ekranından bu bankaya bağlanarak açılır; hesap açarken bankanın SWIFT kodu
            otomatik gelir. Hesabı olan banka silinemez; pasife alınır.
          </p>
        )}
      />
    </>
  );
}
