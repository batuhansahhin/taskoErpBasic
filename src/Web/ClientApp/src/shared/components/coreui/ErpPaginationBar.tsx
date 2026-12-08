import { CPagination, CPaginationItem } from '@coreui/react';
import { ChevronLeft, ChevronRight } from 'lucide-react';

type ErpPaginationBarProps = {
  totalItems: number;
  page: number;
  pageSize: number;
  onPageChange: (page: number) => void;
};

export function ErpPaginationBar({
  totalItems,
  page,
  pageSize,
  onPageChange,
}: ErpPaginationBarProps) {
  const totalPages = Math.max(1, Math.ceil(totalItems / pageSize));
  const safePage = Math.min(page, totalPages);
  const startIdx = totalItems === 0 ? 0 : (safePage - 1) * pageSize + 1;
  const endIdx = Math.min(safePage * pageSize, totalItems);

  const pages: number[] = [];
  const windowStart = Math.max(1, safePage - 2);
  const windowEnd = Math.min(totalPages, windowStart + 4);
  for (let p = windowStart; p <= windowEnd; p += 1) {
    pages.push(p);
  }

  return (
    <div className="tasko-pagination-bar">
      <small className="text-body-secondary">
        Toplam <strong className="text-body">{totalItems}</strong> kayıttan{' '}
        <strong className="text-body">{startIdx}–{endIdx}</strong> arası gösteriliyor
      </small>
      <CPagination size="sm" className="mb-0" aria-label="Sayfalama">
        <CPaginationItem
          disabled={safePage <= 1}
          aria-label="Önceki sayfa"
          onClick={() => safePage > 1 && onPageChange(safePage - 1)}
        >
          <ChevronLeft size={14} />
        </CPaginationItem>
        {pages.map(p => (
          <CPaginationItem
            key={p}
            active={p === safePage}
            onClick={() => onPageChange(p)}
          >
            {p}
          </CPaginationItem>
        ))}
        <CPaginationItem
          disabled={safePage >= totalPages}
          aria-label="Sonraki sayfa"
          onClick={() => safePage < totalPages && onPageChange(safePage + 1)}
        >
          <ChevronRight size={14} />
        </CPaginationItem>
      </CPagination>
    </div>
  );
}
