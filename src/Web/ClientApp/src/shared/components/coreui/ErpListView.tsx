import { type ReactNode, useEffect, useState } from 'react';
import { useLocation } from 'react-router-dom';
import {
  CAlert,
  CBadge,
  CButton,
  CCard,
  CCardFooter,
  CFormInput,
  CInputGroup,
  CInputGroupText,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Search, SlidersHorizontal, Star, X } from 'lucide-react';
import { readFavorites, toggleFavorite } from '../../../app/favorites';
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
};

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
};

function loadSavedColumns(storageKey: string, defaults: string[], allKeys: string[]): string[] {
  try {
    const raw = localStorage.getItem(storageKey);
    if (!raw) return defaults;
    const parsed = JSON.parse(raw);
    if (!Array.isArray(parsed)) return defaults;
    const valid = parsed.filter((key): key is string => typeof key === 'string' && allKeys.includes(key));
    return valid.length > 0 ? valid : defaults;
  } catch {
    return defaults;
  }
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
}: ErpListViewProps<T>) {
  const { pathname } = useLocation();
  const defaultKeys = columns.filter(c => !c.defaultHidden).map(c => c.key);
  const allKeys = columns.map(c => c.key);

  const [drawerOpen, setDrawerOpen] = useState(false);
  const [page, setPage] = useState(1);
  const [favSaved, setFavSaved] = useState(() => readFavorites().includes(pathname));
  const [visibleKeys, setVisibleKeys] = useState<string[]>(() => loadSavedColumns(storageKey, defaultKeys, allKeys));

  useEffect(() => {
    setVisibleKeys(loadSavedColumns(storageKey, defaultKeys, allKeys));
    setPage(1);
  }, [storageKey]);

  useEffect(() => {
    const refresh = () => setFavSaved(readFavorites().includes(pathname));
    refresh();
    window.addEventListener('tasko-favorites', refresh);
    return () => window.removeEventListener('tasko-favorites', refresh);
  }, [pathname]);

  const toggleColumn = (key: string) => {
    const col = columns.find(c => c.key === key);
    if (col?.locked) return;
    setVisibleKeys(current => {
      const next = current.includes(key)
        ? (current.length > 1 ? current.filter(k => k !== key) : current)
        : [...current, key];
      try {
        localStorage.setItem(storageKey, JSON.stringify(next));
      } catch {
        // ignore storage quota errors
      }
      return next;
    });
  };

  const resetColumns = () => {
    setVisibleKeys(defaultKeys);
    try {
      localStorage.removeItem(storageKey);
    } catch {
      // ignore
    }
  };

  const activeColumns = columns.filter(c => visibleKeys.includes(c.key));
  const totalPages = Math.max(1, Math.ceil(rows.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pagedRows = rows.slice((safePage - 1) * pageSize, safePage * pageSize);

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
            <CButton
              type="button"
              size="sm"
              color="light"
              className={favSaved ? 'tasko-fav-icon-btn is-saved' : 'tasko-fav-icon-btn'}
              title={favSaved ? 'Favorilerden çıkar' : 'Favorilere ekle'}
              aria-label={favSaved ? 'Favorilerden çıkar' : 'Favorilere ekle'}
              onClick={() => toggleFavorite(pathname)}
            >
              <Star size={15} fill={favSaved ? 'currentColor' : 'none'} aria-hidden="true" />
            </CButton>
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
          className={onRowClick ? 'tasko-cui-table tasko-clickable-table mb-0' : 'tasko-cui-table mb-0'}
          id={tableId}
        >
          <CTableHead>
            <CTableRow>
              {activeColumns.map(col => (
                <CTableHeaderCell key={col.key} className={col.align === 'end' ? 'text-end' : undefined}>
                  {col.label}
                </CTableHeaderCell>
              ))}
              {rowActions && <CTableHeaderCell className="text-end" style={{ width: '3.5rem' }}></CTableHeaderCell>}
            </CTableRow>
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
          <ErpPaginationBar
            totalItems={rows.length}
            page={safePage}
            pageSize={pageSize}
            onPageChange={setPage}
          />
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
