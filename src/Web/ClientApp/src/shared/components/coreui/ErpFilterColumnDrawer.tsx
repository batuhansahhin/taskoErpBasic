import type { ReactNode } from 'react';
import {
  CButton,
  CFormCheck,
  COffcanvas,
  COffcanvasBody,
  COffcanvasHeader,
  COffcanvasTitle,
} from '@coreui/react';
import { RotateCcw, SlidersHorizontal } from 'lucide-react';

export type ErpColumnOption = {
  key: string;
  label: string;
  locked?: boolean;
};

type ErpFilterColumnDrawerProps = {
  visible: boolean;
  onClose: () => void;
  title?: string;
  filters?: ReactNode;
  columns: ErpColumnOption[];
  visibleColumnKeys: string[];
  onToggleColumn: (key: string) => void;
  onResetColumns: () => void;
  onResetFilters?: () => void;
};

export function ErpFilterColumnDrawer({
  visible,
  onClose,
  title = 'Filtrele & Kolonlar',
  filters,
  columns,
  visibleColumnKeys,
  onToggleColumn,
  onResetColumns,
  onResetFilters,
}: ErpFilterColumnDrawerProps) {
  return (
    <COffcanvas
      placement="end"
      visible={visible}
      onHide={onClose}
      className="tasko-filter-drawer"
    >
      <COffcanvasHeader className="border-bottom">
        <COffcanvasTitle className="d-inline-flex align-items-center gap-2 fs-6 fw-bold">
          <SlidersHorizontal size={16} aria-hidden="true" />
          <span>{title}</span>
        </COffcanvasTitle>
        <button type="button" className="btn-close" aria-label="Kapat" onClick={onClose} />
      </COffcanvasHeader>

      <COffcanvasBody className="d-flex flex-column gap-4 tasko-calm-form p-3">
        {filters && (
          <section className="d-flex flex-column gap-3">
            <div className="d-flex align-items-center justify-content-between">
              <h3 className="h6 fw-bold mb-0">Filtreler</h3>
              {onResetFilters && (
                <CButton type="button" size="sm" color="light" className="tasko-btn-ghost py-0 px-2" onClick={onResetFilters}>
                  <RotateCcw size={12} aria-hidden="true" />
                  <span>Temizle</span>
                </CButton>
              )}
            </div>
            {filters}
          </section>
        )}

        <section className="d-flex flex-column gap-2 pt-2 border-top">
          <div className="d-flex align-items-center justify-content-between mb-1">
            <h3 className="h6 fw-bold mb-0">Görünür Kolonlar</h3>
            <CButton type="button" size="sm" color="light" className="tasko-btn-ghost py-0 px-2" onClick={onResetColumns}>
              <RotateCcw size={12} aria-hidden="true" />
              <span>Varsayılan</span>
            </CButton>
          </div>
          <div className="d-flex flex-column gap-2">
            {columns.map(col => (
              <CFormCheck
                key={col.key}
                id={`col-toggle-${col.key}`}
                label={col.label}
                checked={visibleColumnKeys.includes(col.key)}
                disabled={col.locked}
                onChange={() => onToggleColumn(col.key)}
              />
            ))}
          </div>
        </section>

        <div className="mt-auto pt-3 border-top d-flex justify-content-end">
          <CButton type="button" size="sm" color="primary" onClick={onClose}>
            Uygula
          </CButton>
        </div>
      </COffcanvasBody>
    </COffcanvas>
  );
}
