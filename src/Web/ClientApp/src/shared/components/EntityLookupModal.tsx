import { useEffect, useMemo, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { Maximize2, Minimize2, X } from 'lucide-react';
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
  const [host, setHost] = useState<HTMLDivElement | null>(null);
  const [query, setQuery] = useState(initialQuery);
  const [sortKey, setSortKey] = useState(columns[0]?.key ?? '');
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('asc');
  const [page, setPage] = useState(1);
  const [selectedKey, setSelectedKey] = useState<string | number | null>(null);
  const [full, setFull] = useState(false);
  const searchRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    const node = document.createElement('div');
    const mount = document.getElementById('root') ?? document.body;
    mount.appendChild(node);
    setHost(node);
    return () => node.remove();
  }, []);

  useEffect(() => {
    searchRef.current?.focus();
    searchRef.current?.select();
  }, [host]);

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
      if (event.key === 'Escape') {
        event.preventDefault();
        onClose();
        return;
      }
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

  if (!host) return null;

  return createPortal(
    <>
      <button type="button" className="drawer-backdrop modal-backdrop entity-lookup-backdrop" aria-label="Kapat" onClick={onClose} />
      <div className={full ? 'entity-lookup is-full' : 'entity-lookup'} id={dialogId} role="dialog" aria-modal="true" aria-labelledby={titleId}>
        <header className="entity-lookup-head">
          <h2 id={titleId}>{title}</h2>
          <div>
            <button type="button" className="lookup-icon" title={full ? 'Küçült' : 'Tam ekran'} aria-label={full ? 'Küçült' : 'Tam ekran'} onClick={() => setFull(current => !current)}>
              {full ? <Minimize2 size={16} /> : <Maximize2 size={16} />}
            </button>
            <button type="button" className="lookup-icon" title="Kapat" aria-label="Kapat" onClick={onClose}>
              <X size={16} />
            </button>
          </div>
        </header>
        <div className="lookup-search">
          <input
            id={searchId}
            ref={searchRef}
            value={query}
            placeholder="Ara"
            onChange={event => {
              setQuery(event.target.value);
              setPage(1);
            }}
          />
          <button type="button" onClick={() => searchRef.current?.focus()}>Arama</button>
        </div>
        <div className="table-scroll lookup-table-scroll">
          <table className="lookup-table">
            <thead>
              <tr>
                {columns.map(column => (
                  <th key={column.key} className={column.align === 'end' ? 'num' : undefined}>
                    <button type="button" className="sort-head" onClick={() => toggleSort(column.key)}>
                      {column.title}
                      <span aria-hidden="true">{sortKey === column.key ? (sortDir === 'asc' ? '↑' : '↓') : '↕'}</span>
                    </button>
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {visible.length === 0 && (
                <tr><td colSpan={columns.length}>Kayıt yok.</td></tr>
              )}
              {visible.map(row => {
                const key = rowKey(row);
                return (
                  <tr
                    key={key}
                    id={rowId?.(row)}
                    className={key === selectedKey ? 'is-selected' : undefined}
                    onClick={() => setSelectedKey(key)}
                    onDoubleClick={() => onConfirm(row)}
                  >
                    {columns.map(column => (
                      <td key={column.key} className={column.align === 'end' ? 'num' : undefined}>
                        {column.render ? column.render(row) : shown(column.value(row))}
                      </td>
                    ))}
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        <footer className="lookup-foot">
          <div className="lookup-pages" aria-label="Sayfalar">
            <button type="button" disabled={safePage <= 1} onClick={() => setPage(safePage - 1)}>&lt;</button>
            {pages.map(number => (
              <button key={number} type="button" aria-current={number === safePage ? 'page' : undefined} onClick={() => setPage(number)}>{number}</button>
            ))}
            <button type="button" disabled={safePage >= pageCount} onClick={() => setPage(safePage + 1)}>&gt;</button>
          </div>
          <p>Gösteriliyor: {from}-{to} / {filtered.length} kayıt</p>
        </footer>
        <div className="lookup-actions">
          <button type="button" disabled={!selected} onClick={() => selected && onConfirm(selected)}>Tamam</button>
          <button type="button" className="secondary" onClick={onClose}>İptal</button>
        </div>
      </div>
    </>,
    host,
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
  currency?: string | null;
};

export const partyLookupColumns: LookupColumn<PartyLookupRow>[] = [
  { key: 'code', title: 'Cari Kodu', value: row => row.code || '' },
  { key: 'name', title: 'Unvan / Ad Soyad', value: row => row.name || '' },
  { key: 'phone', title: 'Telefon', value: row => row.phone || '' },
  { key: 'balance', title: 'Güncel Bakiye', align: 'end', value: row => (row.balance == null ? null : Number(row.balance)), render: row => (row.balance == null ? '—' : money(row.balance)) },
  { key: 'currency', title: 'Para Birimi', value: row => row.currency || 'TRY' },
];

type CategoryLookupRow = {
  code?: string;
  name?: string;
};

export const categoryLookupColumns: LookupColumn<CategoryLookupRow>[] = [
  { key: 'code', title: 'Kategori Kodu', value: row => row.code || '' },
  { key: 'name', title: 'Kategori Adı', value: row => row.name || '' },
];
