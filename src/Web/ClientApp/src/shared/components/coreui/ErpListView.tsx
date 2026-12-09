import { type ReactNode, useEffect, useMemo, useState } from 'react';
import {
  CAlert,
  CBadge,
  CButton,
  CCard,
  CCardFooter,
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
import { ArrowDown, ArrowUp, ArrowUpDown, Search, SlidersHorizontal, X } from 'lucide-react';
import { isStringArray, readPreference, removePreference, writePreference } from '../../storage/preferences';
import { ErpFilterColumnDrawer } from './ErpFilterColumnDrawer';
import { ErpPageHeader } from './ErpPageHeader';
import { ErpPaginationBar } from './ErpPaginationBar';
import { type ErpRowActionItem, ErpRowActions } from './ErpRowActions';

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
};

export type ErpColumnFilter<T> =
  | { type: 'text'; value: (row: T) => string | null | undefined }
  | { type: 'select'; options: { value: string; label: string }[]; value: (row: T) => string };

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
  onRowClick?: (row: T) => void;
  rowActions?: (row: T) => ErpRowActionItem[];
  emptyText?: string;
  pageSize?: number;
  /** Sunucu sayfalaması: `rows` yalnız geçerli sayfadır, toplamı sunucu verir. */
  serverPaging?: { page: number; pageSize: number; totalCount: number; onPageChange: (page: number) => void };
  /** Tablonun üstünde, arama kutusunun yanında duran ek içerik (ör. toplu işlem butonu). */
  toolbar?: ReactNode;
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
  onRowClick,
  rowActions,
  emptyText = 'Kayıt bulunamadı.',
  pageSize = 15,
  serverPaging,
  toolbar,
}: ErpListViewProps<T>) {
  const defaultKeys = columns.filter(c => !c.defaultHidden).map(c => c.key);
  const allKeys = columns.map(c => c.key);

  const [drawerOpen, setDrawerOpen] = useState(false);
  const [page, setPage] = useState(1);
  const [visibleKeys, setVisibleKeys] = useState<string[]>(() => loadSavedColumns(storageKey, defaultKeys, allKeys));
  const [sort, setSort] = useState<SortState>(null);
  const [columnFilters, setColumnFilters] = useState<Record<string, string>>({});

  useEffect(() => {
    setVisibleKeys(loadSavedColumns(storageKey, defaultKeys, allKeys));
    setPage(1);
    setSort(null);
    setColumnFilters({});
  }, [storageKey]);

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
  // Sunucu sayfalamasında yalnız geçerli sayfa elimizde olduğundan kolon sıralama/filtre kapalıdır.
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
          {columnFilterCount > 0 && (
            <button type="button" className="tasko-clear-chips-btn" onClick={() => { setColumnFilters({}); setPage(1); }}>
              Kolon filtrelerini temizle ({columnFilterCount})
            </button>
          )}
          {toolbar && <div className="d-flex align-items-center gap-2 ms-auto">{toolbar}</div>}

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

        <CTable
          hover
          responsive
          className={['tasko-cui-table', onRowClick ? 'tasko-clickable-table' : '', hasFilterRow ? 'tasko-grid-table' : '', 'mb-0'].filter(Boolean).join(' ')}
          id={tableId}
        >
          <CTableHead>
            <CTableRow>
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
              {rowActions && <CTableHeaderCell className="text-end" style={{ width: '3.5rem' }}></CTableHeaderCell>}
            </CTableRow>
            {hasFilterRow && (
              <CTableRow className="tasko-filter-row">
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
                {rowActions && <CTableHeaderCell />}
              </CTableRow>
            )}
          </CTableHead>
          <CTableBody>
            {pagedRows.length === 0 && (
              <CTableRow>
                <CTableDataCell
                  colSpan={activeColumns.length + (rowActions ? 1 : 0)}
                  className="text-center text-body-secondary py-4"
                >
                  {emptyText}
                </CTableDataCell>
              </CTableRow>
            )}
            {pagedRows.map(row => (
              <CTableRow
                key={rowKey(row)}
                className={onRowClick ? 'tasko-clickable-row' : undefined}
                onClick={onRowClick ? () => onRowClick(row) : undefined}
              >
                {activeColumns.map(col => (
                  <CTableDataCell key={col.key} className={col.align === 'end' ? 'text-end' : undefined}>
                    {col.render(row)}
                  </CTableDataCell>
                ))}
                {rowActions && (
                  <CTableDataCell className="text-end">
                    <ErpRowActions items={rowActions(row)} />
                  </CTableDataCell>
                )}
              </CTableRow>
            ))}
          </CTableBody>
        </CTable>

        <CCardFooter className="bg-transparent border-top px-3 py-2">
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
