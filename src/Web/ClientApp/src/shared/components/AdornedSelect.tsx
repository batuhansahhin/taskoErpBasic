import type { ReactNode } from 'react';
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

export function AdornedSelect({ id, value, onChange, onAdd, onEdit, onBrowse, browseLabel = 'Listeden Seç', children, required, disabled }: AdornedSelectProps) {
  const canEdit = Boolean(onEdit && value);
  return (
    <div className="inset-control">
      {(onAdd || canEdit || onBrowse) && (
        <div className="inset-tools">
          {onBrowse && (
            <button id={`${id}-browse`} type="button" className="inset-icon" title={browseLabel} aria-label={browseLabel} onClick={onBrowse}>
              <List size={16} />
            </button>
          )}
          {onAdd && (
            <button id={`${id}-add`} type="button" className="inset-icon" title="Yeni Ekle" aria-label="Yeni Ekle" onClick={onAdd}>
              <Plus size={16} />
            </button>
          )}
          {canEdit && (
            <button id={`${id}-edit`} type="button" className="inset-icon" title="Düzenle" aria-label="Düzenle" onClick={onEdit}>
              <Pencil size={16} />
            </button>
          )}
        </div>
      )}
      <select id={id} value={value} required={required} disabled={disabled} onChange={event => onChange(event.target.value)}>
        {children}
      </select>
    </div>
  );
}
