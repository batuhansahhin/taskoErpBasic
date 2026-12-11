import type { ReactNode } from 'react';
import {
  CModal,
  CModalBody,
  CModalFooter,
  CModalHeader,
  CModalTitle,
} from '@coreui/react';

type ErpQuickModalProps = {
  visible: boolean;
  title: string;
  subtitle?: string;
  onClose: () => void;
  children: ReactNode;
  footer?: ReactNode;
  size?: 'sm' | 'lg' | 'xl';
  /** Dışarı tıklayınca ve Esc ile kapanmaz (ör. bir kez gösterilen giriş kodu). */
  staticBackdrop?: boolean;
};

export function ErpQuickModal({
  visible,
  title,
  subtitle,
  onClose,
  children,
  footer,
  size,
  staticBackdrop = false,
}: ErpQuickModalProps) {
  return (
    <CModal visible={visible} onClose={onClose} size={size} alignment="center" backdrop={staticBackdrop ? 'static' : true} keyboard={!staticBackdrop}>
      <CModalHeader>
        <div>
          <CModalTitle>{title}</CModalTitle>
          {subtitle && <small className="text-body-secondary font-monospace d-block">{subtitle}</small>}
        </div>
      </CModalHeader>
      <CModalBody>{children}</CModalBody>
      {footer && <CModalFooter>{footer}</CModalFooter>}
    </CModal>
  );
}
