import { useEffect, useState } from 'react';
import { CButton, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { Download, FileCheck2, Upload } from 'lucide-react';
import { errorText } from '../../shared/api/httpClient';
import { ErpListView, ErpQuickModal, ErpStatusBadge, type ErpActiveFilterChip, type ErpListColumn } from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import {
  compareMigrationBalances,
  downloadMigrationTemplate,
  getMigrationChecks,
  type MigrationBalanceComparison,
  type MigrationBalanceRow,
  type MigrationCheck,
  type MigrationChecks,
} from './api/setupApi';

type View = 'checks' | 'compare';
const isView = oneOf<View>('checks', 'compare');

function amount(value: number | null | undefined) {
  if (value === null || value === undefined) return '—';
  return Number(value).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 5 });
}

function includes(values: (string | null | undefined)[], term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return values.some(value => (value ?? '').toLocaleLowerCase('tr-TR').includes(needle));
}

const balanceStatus: Record<MigrationBalanceRow['status'], { tone: 'success' | 'warning' | 'danger'; label: string }> = {
  Equal: { tone: 'success', label: 'Eşit' },
  Different: { tone: 'warning', label: 'Fark' },
  Error: { tone: 'danger', label: 'Hata' },
};

/** Sprint 10.3: veri göçü doğrulama — iç tutarlılık ve eski sistem bakiyeleriyle karşılaştırma (veri değiştirmez). */
export function MigrationCheckPage() {
  const [view, setView, resetView] = usePreference<View>('filters.migration.view', 'checks', isView);
  const [checks, setChecks] = useState<MigrationChecks | null>(null);
  const [comparison, setComparison] = useState<MigrationBalanceComparison | null>(null);
  const [search, setSearch] = useState('');
  const [error, setError] = useState('');
  const [uploadOpen, setUploadOpen] = useState(false);
  const [file, setFile] = useState<File | null>(null);
  const [uploadError, setUploadError] = useState('');
  const [comparing, setComparing] = useState(false);

  const loadChecks = () => {
    setError('');
    getMigrationChecks().then(setChecks).catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    loadChecks();
  }, []);

  const compare = async () => {
    if (!file) {
      setUploadError('Kontrol dosyasını seçin.');
      return;
    }

    setComparing(true);
    setUploadError('');
    try {
      setComparison(await compareMigrationBalances(file));
      setView('compare');
      setUploadOpen(false);
    } catch (reason) {
      setUploadError(errorText(reason));
    } finally {
      setComparing(false);
    }
  };

  const download = () => downloadMigrationTemplate().catch(reason => setError(errorText(reason)));

  const term = search.trim();
  const headerActions = (
    <>
      <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => void download()}>
        <Download size={14} aria-hidden="true" />
        <span>Şablon İndir</span>
      </CButton>
      <CButton id="migration-upload" type="button" size="sm" color="primary"
        onClick={() => { setFile(null); setUploadError(''); setUploadOpen(true); }}>
        <Upload size={14} aria-hidden="true" />
        <span>Bakiyeleri Karşılaştır</span>
      </CButton>
    </>
  );
  const drawerFilters = (
    <div>
      <CFormLabel htmlFor="migration-view">Liste</CFormLabel>
      <CFormSelect id="migration-view" size="sm" value={view} onChange={event => setView(event.target.value as View)}>
        <option value="checks">İç kontroller</option>
        <option value="compare">Bakiye karşılaştırması</option>
      </CFormSelect>
    </div>
  );
  const activeFilters: ErpActiveFilterChip[] = view === 'compare'
    ? [{ key: 'view', label: 'Liste: Bakiye karşılaştırması', onRemove: resetView }]
    : [];

  const checkColumns: ErpListColumn<MigrationCheck>[] = [
    { key: 'title', label: 'Kontrol', locked: true, sortValue: row => row.title, render: row => <strong>{row.title}</strong> },
    {
      key: 'passed',
      label: 'Sonuç',
      sortValue: row => row.passed,
      exportValue: row => (row.passed ? 'Geçti' : 'Sorun var'),
      render: row => <ErpStatusBadge tone={row.passed ? 'success' : 'danger'} label={row.passed ? 'Geçti' : 'Sorun var'} />,
    },
    { key: 'detail', label: 'Açıklama', render: row => row.detail },
    {
      key: 'items',
      label: 'Sorunlu kayıtlar (ilk 20)',
      exportValue: row => row.items.join('; '),
      render: row => (row.items.length === 0 ? '—' : (
        <div className="small" style={{ whiteSpace: 'normal' }}>
          {row.items.map(item => <div key={item}>{item}</div>)}
        </div>
      )),
    },
  ];

  const balanceColumns: ErpListColumn<MigrationBalanceRow>[] = [
    { key: 'row', label: 'Satır', sortValue: row => row.rowNumber, render: row => row.rowNumber },
    { key: 'kind', label: 'Tür', sortValue: row => row.kind, filter: { type: 'text', value: row => row.kind }, render: row => row.kind },
    { key: 'code', label: 'Kod', locked: true, sortValue: row => row.code, render: row => row.code },
    { key: 'name', label: 'Ad', render: row => row.name ?? '—' },
    { key: 'warehouse', label: 'Depo', render: row => row.warehouse ?? 'Tümü' },
    { key: 'expected', label: 'Beklenen', align: 'end', exportValue: row => row.expected, render: row => amount(row.expected) },
    { key: 'actual', label: 'Tasko', align: 'end', exportValue: row => row.actual, render: row => amount(row.actual) },
    { key: 'difference', label: 'Fark', align: 'end', sortValue: row => row.difference, exportValue: row => row.difference, render: row => amount(row.difference) },
    {
      key: 'status',
      label: 'Durum',
      sortValue: row => row.status,
      exportValue: row => balanceStatus[row.status].label,
      render: row => <ErpStatusBadge {...balanceStatus[row.status]} />,
    },
    { key: 'error', label: 'Hata', render: row => row.error ?? '—' },
  ];

  const uploadModal = (
    <ErpQuickModal
      visible={uploadOpen}
      title="Bakiyeleri Karşılaştır"
      subtitle="Eski sistemden alınan bakiyeler; veri değişmez"
      onClose={() => setUploadOpen(false)}
      footer={(
        <>
          <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setUploadOpen(false)}>Vazgeç</CButton>
          <CButton id="migration-compare" type="button" size="sm" color="primary" disabled={comparing} onClick={() => void compare()}>
            <FileCheck2 size={14} className="me-1" aria-hidden="true" />
            Karşılaştır
          </CButton>
        </>
      )}
    >
      <div className="d-flex flex-column gap-2">
        <p className="small mb-0">
          Şablondaki kolonlar: Tür (Stok, Müşteri, Tedarikçi, Kasa, Banka), Kod, Depo Kodu (yalnız stok; boşsa tüm depolar), Beklenen Bakiye.
          Carilerde borç bakiyesi artı, alacak bakiyesi eksi yazılır.
        </p>
        {uploadError && <div className="text-danger small">{uploadError}</div>}
        <div>
          <CFormLabel htmlFor="migration-file">Kontrol dosyası (.xlsx)</CFormLabel>
          <CFormInput id="migration-file" type="file" size="sm" accept=".xlsx"
            onChange={event => setFile(event.target.files?.[0] ?? null)} />
        </div>
      </div>
    </ErpQuickModal>
  );

  if (view === 'compare') {
    const message = comparison
      ? comparison.matches
        ? `Sıfır fark: ${comparison.equalCount} bakiye eşit.`
        : `${comparison.equalCount} eşit, ${comparison.differentCount} farklı, ${comparison.errorCount} hatalı satır.`
      : 'Bakiye karşılaştırması için kontrol dosyasını yükleyin.';
    return (
      <>
        <ErpListView
          storageKey="migrationBalances"
          tableId="migration-balances"
          searchId="migration-balance-search"
          icon={<FileCheck2 size={20} strokeWidth={2.1} />}
          title="Göç Doğrulama"
          subtitle="Eski sistem bakiyeleri ile Tasko bakiyeleri"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kod, ad veya tür ara..."
          onSearchChange={setSearch}
          drawerFilters={drawerFilters}
          activeFilters={activeFilters}
          onResetFilters={resetView}
          headerActions={headerActions}
          columns={balanceColumns}
          rows={(comparison?.rows ?? []).filter(row => includes([row.code, row.name, row.kind], term))}
          rowKey={row => row.rowNumber}
          emptyText="Karşılaştırma yok."
          exportFileName="bakiye-karsilastirma"
        />
        {uploadModal}
      </>
    );
  }

  const message = checks
    ? checks.allPassed ? 'Tüm iç kontroller geçti.' : 'Sorunlu kontrolleri canlıya geçmeden düzeltin.'
    : '';
  return (
    <>
      <ErpListView
        storageKey="migrationChecks"
        tableId="migration-checks"
        searchId="migration-check-search"
        icon={<FileCheck2 size={20} strokeWidth={2.1} />}
        title="Göç Doğrulama"
        subtitle="Canlıya geçiş öncesi veri tutarlılığı ve bakiye karşılaştırması"
        error={error}
        message={message}
        searchValue={search}
        searchPlaceholder="Kontrol ara..."
        onSearchChange={setSearch}
        drawerFilters={drawerFilters}
        activeFilters={activeFilters}
        onResetFilters={resetView}
        headerActions={headerActions}
        columns={checkColumns}
        rows={(checks?.checks ?? []).filter(row => includes([row.title, row.detail], term))}
        rowKey={row => row.key}
        emptyText="Kayıt yok."
        exportFileName="goc-kontrolleri"
      />
      {uploadModal}
    </>
  );
}
