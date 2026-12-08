import type { ReactNode } from 'react';

type ModalProps = {
  title: string;
  titleId: string;
  onClose: () => void;
  children: ReactNode;
  wide?: boolean;
};

export function Modal({ title, titleId, onClose, children, wide = false }: ModalProps) {
  return (
    <>
      <button type="button" className="drawer-backdrop modal-backdrop" aria-label="Kapat" onClick={onClose} />
      <div className={wide ? 'modal-card store-modal' : 'modal-card'} role="dialog" aria-labelledby={titleId}>
        <h3 id={titleId}>{title}</h3>
        {children}
      </div>
    </>
  );
}
