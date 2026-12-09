import { useEffect, useMemo, useRef, useState } from 'react';
import {
  CButton,
  CFormInput,
  CInputGroup,
  CInputGroupText,
  CModal,
  CModalBody,
  CModalFooter,
  CModalHeader,
  CModalTitle,
  CPagination,
  CPaginationItem,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { ArrowDown, ArrowUp, ArrowUpDown, Maximize2, Minimize2, Search } from 'lucide-react';
import { money, stockText } from '../utils/formatters';

export type LookupColumn<T> = {
  key: string;
  title: string;
  align?: 'start' | 'end';
  value: (row: T) => string | number | null | undefined;
  render?: (row: T) => string;
};

type EntityLookupModalProps<T> = {
  title: string;
  rows: T[];
  columns: LookupColumn<T>[];
  rowKey: (row: T) => string | number;
  searchText: (row: T) => string;
  onClose: () => void;
  onConfirm: (row: T) => void;
  dialogId?: string;
  titleId?: string;
  searchId?: string;
  rowId?: (row: T) => string;
  initialQuery?: string;
  pageSize?: number;
};

function compare(left: string | number | null | undefined, right: string | number | null | undefined) {
  if (left == null || left === '') return right == null || right === '' ? 0 : 1;
  if (right == null || right === '') return -1;
  if (typeof left === 'number' && typeof right === 'number') return left - right;
  return String(left).localeCompare(String(right), 'tr');
}

function shown(value: string | number | null | undefined) {
  if (value == null || value === '') return '—';
  return String(value);
}

export function EntityLookupModal<T>({
  title,
  rows,
  columns,
  rowKey,
  searchText,
  onClose,
  onConfirm,
  dialogId,
  titleId,
  searchId,
  rowId,
  initialQuery = '',
  pageSize = 20,
}: EntityLookupModalProps<T>) {
  const [query, setQuery] = useState(initialQuery);
  const [sortKey, setSortKey] = useState(columns[0]?.key ?? '');
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('asc');
  const [page, setPage] = useState(1);
  const [selectedKey, setSelectedKey] = useState<string | number | null>(null);
  const [full, setFull] = useState(false);
  const searchRef = useRef<HTMLInputElement>(null);

  const focusSearch = () => {
    searchRef.current?.focus();
    searchRef.current?.select();
  };

  const filtered = useMemo(() => {
    const term = query.trim().toLocaleLowerCase('tr-TR');
    const matched = term
      ? rows.filter(row => searchText(row).toLocaleLowerCase('tr-TR').includes(term))
      : rows;
    const column = columns.find(item => item.key === sortKey) ?? columns[0];
    if (!column) return matched;
    const direction = sortDir === 'asc' ? 1 : -1;
    return [...matched].sort((left, right) => compare(column.value(left), column.value(right)) * direction);
  }, [rows, columns, query, searchText, sortKey, sortDir]);

  const pageCount = Math.max(1, Math.ceil(filtered.length / pageSize));
  const safePage = Math.min(page, pageCount);
  const start = (safePage - 1) * pageSize;
  const visible = filtered.slice(start, start + pageSize);
  const selected = filtered.find(row => rowKey(row) === selectedKey) ?? null;
  const from = filtered.length === 0 ? 0 : start + 1;
  const to = filtered.length === 0 ? 0 : Math.min(start + pageSize, filtered.length);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault();
        if (visible.length === 0) return;
        const current = visible.findIndex(row => rowKey(row) === selectedKey);
        const next = event.key === 'ArrowDown'
          ? Math.min(current + 1, visible.length - 1)
          : Math.max((current < 0 ? 0 : current) - 1, 0);
        setSelectedKey(rowKey(visible[next]));
        return;
      }
      if (event.key !== 'Enter') return;
      const target = event.target as HTMLElement | null;
      if (target?.closest('button')) return;
      if (!selected) return;
      event.preventDefault();
      onConfirm(selected);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose, onConfirm, selected, selectedKey, visible]);

  const toggleSort = (key: string) => {
    setPage(1);
    if (sortKey === key) {
      setSortDir(current => (current === 'asc' ? 'desc' : 'asc'));
      return;
    }
    setSortKey(key);
    setSortDir('asc');
  };

  const pages = Array.from({ length: pageCount }, (_, index) => index + 1).filter(number => (
    pageCount <= 7 || Math.abs(number - safePage) <= 2 || number === 1 || number === pageCount
  ));

  const sortIcon = (key: string) => {
    if (sortKey !== key) return <ArrowUpDown size={12} aria-hidden="true" className="opacity-50" />;
    return sortDir === 'asc' ? <ArrowUp size={12} aria-hidden="true" /> : <ArrowDown size={12} aria-hidden="true" />;
  };

  return (
    <CModal
      visible
      size="xl"
      fullscreen={full}
      alignment="center"
      scrollable
      id={dialogId}
      aria-labelledby={titleId}
      className="entity-lookup-modal"
      onShow={focusSearch}
      onClose={onClose}
    >
      <CModalHeader>
        <CModalTitle id={titleId}>{title}</CModalTitle>
        <CButton
          type="button"
          size="sm"
          color="link"
          className="text-body-secondary ms-auto me-2 p-1"
          title={full ? 'Küçült' : 'Tam ekran'}
          aria-label={full ? 'Küçült' : 'Tam ekran'}
          onClick={() => setFull(current => !current)}
        >
          {full ? <Minimize2 size={16} /> : <Maximize2 size={16} />}
        </CButton>
      </CModalHeader>
      <CModalBody className="d-flex flex-column gap-3">
        <CInputGroup size="sm">
          <CInputGroupText><Search size={14} aria-hidden="true" /></CInputGroupText>
          <CFormInput
            id={searchId}
            ref={searchRef}
            value={query}
            placeholder="Ara"
            aria-label="Ara"
            onChange={event => {
              setQuery(event.target.value);
              setPage(1);
            }}
          />
        </CInputGroup>
        <div className="table-responsive">
          <CTable small hover className="tasko-cui-table mb-0">
            <CTableHead>
              <CTableRow>
                {columns.map(column => (
                  <CTableHeaderCell key={column.key} className={column.align === 'end' ? 'text-end' : undefined}>
                    <CButton
                      type="button"
                      size="sm"
                      color="link"
                      className="p-0 text-reset fw-semibold text-decoration-none d-inline-flex align-items-center gap-1"
                      onClick={() => toggleSort(column.key)}
                    >
                      {column.title}
                      {sortIcon(column.key)}
                    </CButton>
                  </CTableHeaderCell>
                ))}
              </CTableRow>
            </CTableHead>
            <CTableBody>
              {visible.length === 0 && (
                <CTableRow><CTableDataCell colSpan={columns.length} className="text-body-secondary">Kayıt yok.</CTableDataCell></CTableRow>
              )}
              {visible.map(row => {
                const key = rowKey(row);
                return (
                  <CTableRow
                    key={key}
                    id={rowId?.(row)}
                    active={key === selectedKey}
                    className={key === selectedKey ? 'is-selected' : undefined}
                    style={{ cursor: 'pointer' }}
                    onClick={() => setSelectedKey(key)}
                    onDoubleClick={() => onConfirm(row)}
                  >
                    {columns.map(column => (
                      <CTableDataCell key={column.key} className={column.align === 'end' ? 'text-end' : undefined}>
                        {column.render ? column.render(row) : shown(column.value(row))}
                      </CTableDataCell>
                    ))}
                  </CTableRow>
                );
              })}
            </CTableBody>
          </CTable>
        </div>
      </CModalBody>
      <CModalFooter className="justify-content-between">
        <div className="d-flex align-items-center gap-3">
          <CPagination size="sm" className="mb-0" aria-label="Sayfalar">
            <CPaginationItem as="button" disabled={safePage <= 1} onClick={() => setPage(safePage - 1)} aria-label="Önceki">&lsaquo;</CPaginationItem>
            {pages.map(number => (
              <CPaginationItem as="button" key={number} active={number === safePage} onClick={() => setPage(number)}>{number}</CPaginationItem>
            ))}
            <CPaginationItem as="button" disabled={safePage >= pageCount} onClick={() => setPage(safePage + 1)} aria-label="Sonraki">&rsaquo;</CPaginationItem>
          </CPagination>
          <small className="text-body-secondary">Gösteriliyor: {from}-{to} / {filtered.length} kayıt</small>
        </div>
        <div className="d-flex gap-2">
          <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={onClose}>İptal</CButton>
          <CButton type="button" size="sm" color="primary" disabled={!selected} onClick={() => selected && onConfirm(selected)}>Tamam</CButton>
        </div>
      </CModalFooter>
    </CModal>
  );
}

type ProductLookupRow = {
  code?: string;
  name?: string;
  barcode?: string | null;
  storePrice?: number | null;
  salePrice?: number | null;
  unitPrice?: number | null;
  onHand?: number | null;
  netQuantity?: number | null;
  quantity?: number | null;
};

function productPrice(row: ProductLookupRow) {
  if (row.storePrice == null && row.salePrice == null && row.unitPrice == null) return null;
  return Number(row.storePrice ?? row.salePrice ?? row.unitPrice ?? 0);
}

function productStock(row: ProductLookupRow) {
  if (row.onHand == null && row.netQuantity == null && row.quantity == null) return null;
  return Number(row.onHand ?? row.netQuantity ?? row.quantity ?? 0);
}

export const productLookupColumns: LookupColumn<ProductLookupRow>[] = [
  { key: 'code', title: 'Stok Kodu', value: row => row.code || '' },
  { key: 'name', title: 'Ürün Adı', value: row => row.name || '' },
  { key: 'barcode', title: 'Barkod', value: row => row.barcode || '' },
  { key: 'price', title: 'Satış Fiyatı (TL)', align: 'end', value: productPrice, render: row => (productPrice(row) == null ? '—' : money(productPrice(row))) },
  { key: 'stock', title: 'Stok Adedi', align: 'end', value: productStock, render: row => (productStock(row) == null ? '—' : stockText(productStock(row))) },
];

type PartyLookupRow = {
  code?: string;
  name?: string;
  phone?: string | null;
  balance?: number | null;
};

export const partyLookupColumns: LookupColumn<PartyLookupRow>[] = [
  { key: 'code', title: 'Cari Kodu', value: row => row.code || '' },
  { key: 'name', title: 'Unvan / Ad Soyad', value: row => row.name || '' },
  { key: 'phone', title: 'Telefon', value: row => row.phone || '' },
  { key: 'balance', title: 'Güncel Bakiye', align: 'end', value: row => (row.balance == null ? null : Number(row.balance)), render: row => (row.balance == null ? '—' : money(row.balance)) },
];

type CategoryLookupRow = {
  code?: string;
  name?: string;
};

export const categoryLookupColumns: LookupColumn<CategoryLookupRow>[] = [
  { key: 'code', title: 'Kategori Kodu', value: row => row.code || '' },
  { key: 'name', title: 'Kategori Adı', value: row => row.name || '' },
];
