import { isValidElement, type ReactNode, useEffect, useMemo, useRef, useState } from 'react';
import {
  CAlert,
  CBadge,
  CButton,
  CCard,
  CCardFooter,
  CDropdown,
  CDropdownItem,
  CDropdownMenu,
  CDropdownToggle,
  CFormCheck,
  CFormInput,
  CFormSelect,
  CInputGroup,
  CInputGroupText,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { ArrowDown, ArrowUp, ArrowUpDown, Columns3, Download, RotateCcw, Search, SlidersHorizontal, X } from 'lucide-react';
import { isStringArray, readPreference, removePreference, writePreference } from '../../storage/preferences';
import { recordExport } from '../../api/exportAuditApi';
import { ErpFilterColumnDrawer } from './ErpFilterColumnDrawer';
import { ErpPageHeader } from './ErpPageHeader';
import { ErpPaginationBar } from './ErpPaginationBar';
import { type ErpRowActionItem, ErpRowActions } from './ErpRowActions';

export type ErpColumnFilter<T> =
  | { type: 'text'; value: (row: T) => string | null | undefined }
  | { type: 'select'; options: { value: string; label: string }[]; value: (row: T) => string };

export type ErpListColumn<T> = {
  key: string;
  label: string;
  locked?: boolean;
  defaultHidden?: boolean;
  align?: 'start' | 'end';
  render: (row: T) => ReactNode;
  /** Verilirse başlığa tıklayınca sıralanır (artan → azalan → kapalı). */
  sortValue?: (row: T) => string | number | boolean | null | undefined;
  /** Verilirse başlığın altındaki filtre satırında metin kutusu ya da seçim listesi çıkar. */
  filter?: ErpColumnFilter<T>;
  /** Dışa aktarımda (CSV/Excel) hücre metni; verilmezse filter/sortValue veya render metninden otomatik okunur. */
  exportValue?: (row: T) => string | number | boolean | null | undefined;
};

type SortState = { key: string; direction: 'asc' | 'desc' } | null;

const turkishCollator = new Intl.Collator('tr-TR', { numeric: true, sensitivity: 'base' });

function compareValues(left: string | number | boolean | null | undefined, right: string | number | boolean | null | undefined) {
  if (left === right) return 0;
  if (left === null || left === undefined || left === '') return 1;
  if (right === null || right === undefined || right === '') return -1;
  if (typeof left === 'number' && typeof right === 'number') return left - right;
  if (typeof left === 'boolean' && typeof right === 'boolean') return left ? -1 : 1;
  return turkishCollator.compare(String(left), String(right));
}

function normalize(value: string) {
  return value.toLocaleLowerCase('tr-TR').trim();
}

function extractNodeText(node: ReactNode): string {
  if (node === null || node === undefined || typeof node === 'boolean') return '';
  if (typeof node === 'string' || typeof node === 'number') return String(node);
  if (Array.isArray(node)) return node.map(extractNodeText).filter(Boolean).join(' ').trim();
  if (isValidElement<{ children?: ReactNode; label?: string }>(node)) {
    if (typeof node.props.label === 'string') return node.props.label;
    return extractNodeText(node.props.children);
  }
  return '';
}

function escapeCsvCell(raw: string): string {
  const cleaned = raw.replace(/\r?\n/g, ' ').trim();
  if (cleaned.includes(';') || cleaned.includes('"')) {
    return `"${cleaned.replace(/"/g, '""')}"`;
  }
  return cleaned;
}

function slugifyFileName(title: string): string {
  return title
    .toLocaleLowerCase('tr-TR')
    .replace(/ğ/g, 'g')
    .replace(/ü/g, 'u')
    .replace(/ş/g, 's')
    .replace(/ı/g, 'i')
    .replace(/ö/g, 'o')
    .replace(/ç/g, 'c')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '') || 'disa-aktarim';
}

export type ErpActiveFilterChip = {
  key: string;
  label: string;
  onRemove: () => void;
};

type ErpListViewProps<T> = {
  storageKey: string;
  tableId?: string;
  searchId?: string;
  icon: ReactNode;
  title: string;
  subtitle?: string;
  headerActions?: ReactNode;
  error?: string;
  message?: string;
  searchValue: string;
  searchPlaceholder?: string;
  onSearchChange: (value: string) => void;
  drawerFilters?: ReactNode;
  activeFilters?: ErpActiveFilterChip[];
  onResetFilters?: () => void;
  columns: ErpListColumn<T>[];
  rows: T[];
  rowKey: (row: T) => string | number;
  rowActions?: (row: T) => ErpRowActionItem[];
  emptyText?: string;
  pageSize?: number;
  /** Sunucu sayfalaması: `rows` yalnız geçerli sayfadır, toplamı sunucu verir. */
  serverPaging?: { page: number; pageSize: number; totalCount: number; onPageChange: (page: number) => void };
  /** Tablonun üstünde, arama kutusunun yanında duran ek içerik (ör. toplu işlem butonu). */
  toolbar?: ReactNode;
  /**
   * Seçime bağlı toplu işlem düğmeleri: yerleşik seçim kutularıyla seçilen (filtrelenmiş tüm sayfalardaki) satırları alır
   * ve araç çubuğunda gösterir. Sayfa kendi seçim sütununu açmaz.
   */
  selectionActions?: (selectedRows: T[]) => ReactNode;
  /** Seçim değişince (yalnız seçilen kayıtlar değiştiğinde) seçili satırları bildirir; ör. seçime göre önizleme. */
  onSelectionChange?: (selectedRows: T[]) => void;
  /** Dışa aktarım dosya adı (.csv otomatik eklenir). Verilmezse sayfa başlığından üretilir. */
  exportFileName?: string;
  /** Yerleşik "Dışa Aktar" açılır menüsünü gizler. */
  disableExport?: boolean;
  /** Tablo altında, filtrelenmiş tüm satırlar (yalnız geçerli sayfa değil) için özet (ör. Borç/Alacak toplamı). */
  summary?: (shownRows: T[]) => ReactNode;
};

function columnPreference(storageKey: string) {
  return `cols.${storageKey.replace(/^tasko\.cols\./, '')}`;
}

function loadSavedColumns(storageKey: string, defaults: string[], allKeys: string[]): string[] {
  const saved = readPreference(columnPreference(storageKey), defaults, isStringArray);
  const valid = saved.filter(key => allKeys.includes(key));
  return valid.length > 0 ? valid : defaults;
}

export function ErpListView<T>({
  storageKey,
  tableId,
  searchId,
  icon,
  title,
  subtitle,
  headerActions,
  error,
  message,
  searchValue,
  searchPlaceholder = 'Ara...',
  onSearchChange,
  drawerFilters,
  activeFilters = [],
  onResetFilters,
  columns,
  rows,
  rowKey,
  rowActions,
  emptyText = 'Kayıt bulunamadı.',
  pageSize = 15,
  serverPaging,
  toolbar,
  selectionActions,
  onSelectionChange,
  exportFileName,
  disableExport = false,
  summary,
}: ErpListViewProps<T>) {
  const allKeys = columns.map(c => c.key);
  const defaultKeys = allKeys;

  const [drawerOpen, setDrawerOpen] = useState(false);
  const [page, setPage] = useState(1);
  const [visibleKeys, setVisibleKeys] = useState<string[]>(() => loadSavedColumns(storageKey, defaultKeys, allKeys));
  const [sort, setSort] = useState<SortState>(null);
  const [columnFilters, setColumnFilters] = useState<Record<string, string>>({});
  const [selectedKeys, setSelectedKeys] = useState<Set<string>>(() => new Set());

  useEffect(() => {
    setVisibleKeys(loadSavedColumns(storageKey, defaultKeys, allKeys));
    setPage(1);
    setSort(null);
    setColumnFilters({});
    setSelectedKeys(new Set());
  }, [storageKey]);

  // Sayfa, arama veya kolon filtreleri değişince seçim sıfırlanır.
  const currentPageNum = serverPaging ? serverPaging.page : page;
  useEffect(() => {
    setSelectedKeys(new Set());
  }, [currentPageNum, searchValue, columnFilters, rows]);

  const toggleSort = (key: string) => {
    setSort(current => {
      if (!current || current.key !== key) return { key, direction: 'asc' };
      return current.direction === 'asc' ? { key, direction: 'desc' } : null;
    });
    setPage(1);
  };

  const setColumnFilter = (key: string, value: string) => {
    setColumnFilters(current => {
      const next = { ...current };
      if (value === '') delete next[key];
      else next[key] = value;
      return next;
    });
    setPage(1);
  };

  const toggleColumn = (key: string) => {
    const col = columns.find(c => c.key === key);
    if (col?.locked) return;
    setVisibleKeys(current => {
      const next = current.includes(key)
        ? (current.length > 1 ? current.filter(k => k !== key) : current)
        : [...current, key];
      writePreference(columnPreference(storageKey), next);
      return next;
    });
  };

  const resetColumns = () => {
    setVisibleKeys(defaultKeys);
    removePreference(columnPreference(storageKey));
  };

  const activeColumns = columns.filter(c => visibleKeys.includes(c.key));
  const localGrid = !serverPaging;
  const hasFilterRow = localGrid && activeColumns.some(c => c.filter);
  const columnFilterCount = Object.keys(columnFilters).length;

  const shownRows = useMemo(() => {
    if (!localGrid) return rows;
    let result = rows;
    for (const [key, raw] of Object.entries(columnFilters)) {
      const filter = columns.find(c => c.key === key)?.filter;
      if (!filter) continue;
      if (filter.type === 'text') {
        const needle = normalize(raw);
        result = result.filter(row => normalize(filter.value(row) ?? '').includes(needle));
      } else {
        result = result.filter(row => filter.value(row) === raw);
      }
    }
    const sortColumn = sort ? columns.find(c => c.key === sort.key) : undefined;
    if (sort && sortColumn?.sortValue) {
      const read = sortColumn.sortValue;
      const factor = sort.direction === 'asc' ? 1 : -1;
      result = [...result].sort((a, b) => factor * compareValues(read(a), read(b)));
    }
    return result;
  }, [rows, columns, columnFilters, sort, localGrid]);

  const totalPages = Math.max(1, Math.ceil(shownRows.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pagedRows = serverPaging ? rows : shownRows.slice((safePage - 1) * pageSize, safePage * pageSize);

  const pageKeys = useMemo(() => pagedRows.map(row => String(rowKey(row))), [pagedRows, rowKey]);
  const allPageSelected = pageKeys.length > 0 && pageKeys.every(k => selectedKeys.has(k));
  const somePageSelected = pageKeys.some(k => selectedKeys.has(k));

  const toggleSelectAllPage = () => {
    setSelectedKeys(current => {
      const next = new Set(current);
      if (allPageSelected) {
        pageKeys.forEach(k => next.delete(k));
      } else {
        pageKeys.forEach(k => next.add(k));
      }
      return next;
    });
  };

  const toggleSelectRow = (key: string) => {
    setSelectedKeys(current => {
      const next = new Set(current);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });
  };

  const selectedRows = useMemo(
    () => shownRows.filter(row => selectedKeys.has(String(rowKey(row)))),
    [shownRows, selectedKeys, rowKey],
  );

  // Satır dizisi her çizimde yeniden üretilebilir; bildirim yalnız seçilen kayıtların kimlikleri değişince gider.
  const selectionSignature = selectedRows.map(row => String(rowKey(row))).join('|');
  const latestSelection = useRef({ rows: selectedRows, notify: onSelectionChange });
  latestSelection.current = { rows: selectedRows, notify: onSelectionChange };
  useEffect(() => {
    latestSelection.current.notify?.(latestSelection.current.rows);
  }, [selectionSignature]);

  const exportRowsToCsv = (targetRows: T[], scope: string) => {
    if (targetRows.length === 0) return;
    const readCell = (col: ErpListColumn<T>, row: T): string => {
      if (col.exportValue) {
        const val = col.exportValue(row);
        if (val === null || val === undefined) return '';
        if (typeof val === 'boolean') return val ? 'Evet' : 'Hayır';
        return String(val);
      }
      const rendered = extractNodeText(col.render(row));
      if (rendered) return rendered;
      if (col.filter) return col.filter.value(row) ?? '';
      if (col.sortValue) {
        const val = col.sortValue(row);
        return val === null || val === undefined ? '' : String(val);
      }
      return '';
    };

    const headerLine = activeColumns.map(col => escapeCsvCell(col.label)).join(';');
    const dataLines = targetRows.map(row => activeColumns.map(col => escapeCsvCell(readCell(col, row))).join(';'));
    const blob = new Blob([`\uFEFF${[headerLine, ...dataLines].join('\r\n')}`], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    const baseName = exportFileName ? exportFileName.replace(/\.csv$/i, '') : slugifyFileName(title);
    link.href = url;
    link.download = `${baseName}.csv`;
    link.click();
    URL.revokeObjectURL(url);
    void recordExport({
      screen: storageKey,
      label: `${baseName}.csv`,
      rowCount: targetRows.length,
      scope,
      filters: [searchValue.trim() ? `Arama: ${searchValue.trim()}` : '', ...activeFilters.map(chip => chip.label)].filter(Boolean).join(' · ') || undefined,
    });
  };

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader
        icon={icon}
        title={title}
        subtitle={subtitle}
        actions={(
          <>
            <CButton
              type="button"
              size="sm"
              color="light"
              className="tasko-btn-outline"
              onClick={() => setDrawerOpen(true)}
            >
              <SlidersHorizontal size={14} aria-hidden="true" />
              <span>Filtrele / Kolonlar</span>
              {activeFilters.length > 0 && (
                <CBadge color="primary" shape="rounded-pill" className="ms-1">
                  {activeFilters.length}
                </CBadge>
              )}
            </CButton>
            {!disableExport && (
              <CDropdown alignment="end">
                <CDropdownToggle
                  size="sm"
                  color="light"
                  className="tasko-btn-outline d-inline-flex align-items-center gap-1"
                  disabled={shownRows.length === 0}
                >
                  <Download size={14} aria-hidden="true" />
                  <span>Dışa Aktar</span>
                </CDropdownToggle>
                <CDropdownMenu>
                  <CDropdownItem
                    as="button"
                    type="button"
                    disabled={shownRows.length === 0}
                    onClick={() => exportRowsToCsv(shownRows, 'Tüm kayıtlar')}
                  >
                    Tüm kayıtları çıkar ({shownRows.length} kayıt)
                  </CDropdownItem>
                  <CDropdownItem
                    as="button"
                    type="button"
                    disabled={selectedRows.length === 0}
                    onClick={() => exportRowsToCsv(selectedRows, 'Seçili kayıtlar')}
                  >
                    Seçili kayıtları çıkar ({selectedRows.length} kayıt)
                  </CDropdownItem>
                </CDropdownMenu>
              </CDropdown>
            )}
            {headerActions}
          </>
        )}
      />

      {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0 py-2 small">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <div className="tasko-toolbar">
          <CInputGroup size="sm" className="tasko-toolbar-search">
            <CInputGroupText>
              <Search size={14} aria-hidden="true" />
            </CInputGroupText>
            <CFormInput
              id={searchId}
              value={searchValue}
              onChange={event => { onSearchChange(event.target.value); setPage(1); }}
              placeholder={searchPlaceholder}
              aria-label={searchPlaceholder}
            />
          </CInputGroup>
          {selectedRows.length > 0 && (
            <CBadge color="primary" shape="rounded-pill" className="px-2 py-1">
              {selectedRows.length} seçili
            </CBadge>
          )}
          {columnFilterCount > 0 && (
            <button type="button" className="tasko-clear-chips-btn" onClick={() => { setColumnFilters({}); setPage(1); }}>
              Kolon filtrelerini temizle ({columnFilterCount})
            </button>
          )}
          <div className="d-flex align-items-center gap-2 ms-auto">
            {toolbar}
            {selectionActions?.(selectedRows)}
            <CDropdown alignment="end" autoClose="outside">
              <CDropdownToggle
                size="sm"
                color="light"
                className="tasko-btn-outline d-inline-flex align-items-center gap-1"
                aria-label="Görünür kolonları düzenle"
              >
                <Columns3 size={14} aria-hidden="true" />
                <span>Kolonlar</span>
                {activeColumns.length < columns.length && (
                  <CBadge color="secondary" shape="rounded-pill" className="ms-1">
                    {activeColumns.length}/{columns.length}
                  </CBadge>
                )}
              </CDropdownToggle>
              <CDropdownMenu className="tasko-col-popover p-2">
                <div className="d-flex align-items-center justify-content-between gap-2 px-2 pb-2 mb-2 border-bottom">
                  <span className="small fw-semibold">Görünür Kolonlar</span>
                  <button
                    type="button"
                    className="tasko-clear-chips-btn d-inline-flex align-items-center gap-1"
                    onClick={resetColumns}
                  >
                    <RotateCcw size={12} aria-hidden="true" />
                    <span>Tümünü Göster</span>
                  </button>
                </div>
                <div className="d-flex flex-column gap-1 px-2">
                  {columns.map(col => (
                    <CFormCheck
                      key={col.key}
                      id={`toolbar-col-${storageKey}-${col.key}`}
                      label={col.label}
                      checked={visibleKeys.includes(col.key)}
                      disabled={col.locked}
                      onChange={() => toggleColumn(col.key)}
                    />
                  ))}
                </div>
              </CDropdownMenu>
            </CDropdown>
          </div>

          {activeFilters.length > 0 && (
            <div className="tasko-filter-chips">
              {activeFilters.map(chip => (
                <span key={chip.key} className="tasko-filter-chip">
                  <span>{chip.label}</span>
                  <button
                    type="button"
                    aria-label={`${chip.label} filtresini kaldır`}
                    onClick={() => { chip.onRemove(); setPage(1); }}
                  >
                    <X size={12} aria-hidden="true" />
                  </button>
                </span>
              ))}
              {onResetFilters && activeFilters.length > 1 && (
                <button
                  type="button"
                  className="tasko-clear-chips-btn"
                  onClick={() => { onResetFilters(); setPage(1); }}
                >
                  Tümünü Temizle
                </button>
              )}
            </div>
          )}
        </div>

        <div className="tasko-table-scroll">
          <CTable
            hover
            className={['tasko-cui-table', hasFilterRow ? 'tasko-grid-table' : '', 'mb-0'].filter(Boolean).join(' ')}
            id={tableId}
          >
            <CTableHead>
              <CTableRow>
                <CTableHeaderCell className="tasko-col-check">
                  <CFormCheck
                    aria-label="Tümünü seç"
                    checked={allPageSelected}
                    indeterminate={somePageSelected && !allPageSelected}
                    disabled={pageKeys.length === 0}
                    onChange={toggleSelectAllPage}
                  />
                </CTableHeaderCell>
                {activeColumns.map(col => {
                  const sortable = localGrid && col.sortValue !== undefined;
                  const direction = sort?.key === col.key ? sort.direction : undefined;
                  return (
                    <CTableHeaderCell
                      key={col.key}
                      className={col.align === 'end' ? 'text-end' : undefined}
                      aria-sort={direction === 'asc' ? 'ascending' : direction === 'desc' ? 'descending' : sortable ? 'none' : undefined}
                    >
                      {sortable ? (
                        <button
                          type="button"
                          className={`tasko-sort-btn${direction ? ' is-active' : ''}${col.align === 'end' ? ' flex-row-reverse' : ''}`}
                          onClick={() => toggleSort(col.key)}
                          title={`${col.label} kolonuna göre sırala`}
                        >
                          <span>{col.label}</span>
                          {direction === 'asc'
                            ? <ArrowUp size={12} aria-hidden="true" />
                            : direction === 'desc'
                              ? <ArrowDown size={12} aria-hidden="true" />
                              : <ArrowUpDown size={12} aria-hidden="true" />}
                        </button>
                      ) : col.label}
                    </CTableHeaderCell>
                  );
                })}
                {rowActions && <CTableHeaderCell className="tasko-col-actions"></CTableHeaderCell>}
              </CTableRow>
              {hasFilterRow && (
                <CTableRow className="tasko-filter-row">
                  <CTableHeaderCell className="tasko-col-check" />
                  {activeColumns.map(col => (
                    <CTableHeaderCell key={col.key}>
                      {col.filter?.type === 'text' && (
                        <CFormInput
                          size="sm"
                          value={columnFilters[col.key] ?? ''}
                          onChange={event => setColumnFilter(col.key, event.target.value)}
                          aria-label={`${col.label} filtresi`}
                        />
                      )}
                      {col.filter?.type === 'select' && (
                        <CFormSelect
                          size="sm"
                          value={columnFilters[col.key] ?? ''}
                          onChange={event => setColumnFilter(col.key, event.target.value)}
                          aria-label={`${col.label} filtresi`}
                        >
                          <option value="">Seçiniz</option>
                          {col.filter.options.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
                        </CFormSelect>
                      )}
                    </CTableHeaderCell>
                  ))}
                  {rowActions && <CTableHeaderCell className="tasko-col-actions" />}
                </CTableRow>
              )}
            </CTableHead>
            <CTableBody>
              {pagedRows.length === 0 && (
                <CTableRow>
                  <CTableDataCell
                    colSpan={activeColumns.length + 1 + (rowActions ? 1 : 0)}
                    className="text-center text-body-secondary py-4"
                  >
                    {emptyText}
                  </CTableDataCell>
                </CTableRow>
              )}
              {pagedRows.map(row => {
                const key = String(rowKey(row));
                const checked = selectedKeys.has(key);
                return (
                  <CTableRow key={key} className={checked ? 'table-active' : undefined}>
                    <CTableDataCell className="tasko-col-check">
                      <CFormCheck
                        aria-label="Satırı seç"
                        checked={checked}
                        onChange={() => toggleSelectRow(key)}
                      />
                    </CTableDataCell>
                    {activeColumns.map(col => (
                      <CTableDataCell key={col.key} className={col.align === 'end' ? 'text-end' : undefined}>
                        {col.render(row)}
                      </CTableDataCell>
                    ))}
                    {rowActions && (
                      <CTableDataCell className="tasko-col-actions">
                        <ErpRowActions items={rowActions(row)} />
                      </CTableDataCell>
                    )}
                  </CTableRow>
                );
              })}
            </CTableBody>
          </CTable>
        </div>

        <CCardFooter className="bg-transparent border-top px-3 py-2">
          {summary && !serverPaging && <div className="tasko-list-summary">{summary(shownRows)}</div>}
          {serverPaging ? (
            <ErpPaginationBar
              totalItems={serverPaging.totalCount}
              page={serverPaging.page}
              pageSize={serverPaging.pageSize}
              onPageChange={serverPaging.onPageChange}
            />
          ) : (
            <ErpPaginationBar
              totalItems={shownRows.length}
              page={safePage}
              pageSize={pageSize}
              onPageChange={setPage}
            />
          )}
        </CCardFooter>
      </CCard>

      <ErpFilterColumnDrawer
        visible={drawerOpen}
        onClose={() => setDrawerOpen(false)}
        filters={drawerFilters}
        columns={columns.map(c => ({ key: c.key, label: c.label, locked: c.locked }))}
        visibleColumnKeys={visibleKeys}
        onToggleColumn={toggleColumn}
        onResetColumns={resetColumns}
        onResetFilters={onResetFilters}
      />
    </div>
  );
}
