import type { FormEvent, ReactNode } from 'react';
import {
  CAlert,
  CButton,
  COffcanvas,
  COffcanvasBody,
  COffcanvasHeader,
  COffcanvasTitle,
} from '@coreui/react';

type ErpFormDrawerProps = {
  visible: boolean;
  title: string;
  icon?: ReactNode;
  formId: string;
  onClose: () => void;
  onSubmit: (event: FormEvent<HTMLFormElement>) => void;
  children: ReactNode;
  error?: string;
  saving?: boolean;
  submitLabel?: string;
  /** Kaydet butonunun soluna eklenen ikincil aksiyonlar (ör. Sil). */
  extraActions?: ReactNode;
};

/**
 * `+ Yeni [Kayıt]` ve satır menüsündeki `Değiştir` için sağdan açılan form çekmecesi.
 * Liste ekranında satır içi form yerine bu kullanılır.
 */
export function ErpFormDrawer({
  visible,
  title,
  icon,
  formId,
  onClose,
  onSubmit,
  children,
  error,
  saving = false,
  submitLabel = 'Kaydet',
  extraActions,
}: ErpFormDrawerProps) {
  return (
    <COffcanvas placement="end" visible={visible} onHide={onClose} className="tasko-form-drawer">
      <COffcanvasHeader className="border-bottom">
        <COffcanvasTitle className="d-inline-flex align-items-center gap-2 fs-6 fw-bold">
          {icon}
          <span>{title}</span>
        </COffcanvasTitle>
        <button type="button" className="btn-close" aria-label="Kapat" onClick={onClose} />
      </COffcanvasHeader>

      <COffcanvasBody className="p-0 d-flex flex-column">
        <form id={formId} className="d-flex flex-column gap-3 tasko-calm-form p-3 flex-grow-1" onSubmit={onSubmit}>
          {error && <CAlert color="danger" className="mb-0 py-2">{error}</CAlert>}
          {children}
        </form>
        <div className="d-flex justify-content-end gap-2 border-top p-3">
          {extraActions}
          <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={onClose}>
            Vazgeç
          </CButton>
          <CButton type="submit" form={formId} size="sm" color="primary" disabled={saving}>
            {saving ? 'Kaydediliyor…' : submitLabel}
          </CButton>
        </div>
      </COffcanvasBody>
    </COffcanvas>
  );
}
