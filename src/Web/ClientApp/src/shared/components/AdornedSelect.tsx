import type { ReactNode } from 'react';
import { CButton, CFormSelect, CInputGroup } from '@coreui/react';
import { List, Pencil, Plus } from 'lucide-react';

type AdornedSelectProps = {
  id: string;
  value: string;
  onChange: (value: string) => void;
  onAdd?: () => void;
  onEdit?: () => void;
  onBrowse?: () => void;
  browseLabel?: string;
  children: ReactNode;
  required?: boolean;
  disabled?: boolean;
};

export function InsetIconButton({ id, label, onClick, children }: { id?: string; label: string; onClick: () => void; children: ReactNode }) {
  return (
    <CButton id={id} type="button" size="sm" color="light" className="tasko-btn-outline inset-icon" title={label} aria-label={label} onClick={onClick}>
      {children}
    </CButton>
  );
}

export function AdornedSelect({ id, value, onChange, onAdd, onEdit, onBrowse, browseLabel = 'Listeden Seç', children, required, disabled }: AdornedSelectProps) {
  const canEdit = Boolean(onEdit && value);
  return (
    <CInputGroup size="sm" className="inset-control">
      {onBrowse && (
        <InsetIconButton id={`${id}-browse`} label={browseLabel} onClick={onBrowse}>
          <List size={15} aria-hidden="true" />
        </InsetIconButton>
      )}
      {onAdd && (
        <InsetIconButton id={`${id}-add`} label="Yeni Ekle" onClick={onAdd}>
          <Plus size={15} aria-hidden="true" />
        </InsetIconButton>
      )}
      {canEdit && onEdit && (
        <InsetIconButton id={`${id}-edit`} label="Düzenle" onClick={onEdit}>
          <Pencil size={15} aria-hidden="true" />
        </InsetIconButton>
      )}
      <CFormSelect id={id} value={value} required={required} disabled={disabled} onChange={event => onChange(event.target.value)}>
        {children}
      </CFormSelect>
    </CInputGroup>
  );
}
