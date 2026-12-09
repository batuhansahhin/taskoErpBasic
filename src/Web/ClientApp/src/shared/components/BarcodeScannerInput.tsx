import type { KeyboardEvent, Ref } from 'react';
import { CFormInput, CFormLabel, CInputGroup } from '@coreui/react';
import { ProductLookupActions, type QuickProduct } from './ProductLookupActions';

type BarcodeScannerInputProps = {
  id: string;
  value: string;
  onChange: (value: string) => void;
  onScan?: () => void;
  onKeyDown?: (event: KeyboardEvent<HTMLInputElement>) => void;
  onCreated?: (product: QuickProduct) => void;
  selectedId?: number | null;
  inputRef?: Ref<HTMLInputElement>;
  placeholder?: string;
  label?: string;
};

export function BarcodeScannerInput({
  id,
  value,
  onChange,
  onScan,
  onKeyDown,
  onCreated,
  selectedId,
  inputRef,
  placeholder = 'Barkod okutun',
  label = 'Barkod',
}: BarcodeScannerInputProps) {
  const handleKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    onKeyDown?.(event);
    if (event.defaultPrevented || event.key !== 'Enter' || !onScan) return;
    event.preventDefault();
    onScan();
  };

  return (
    <div className="lookup-field">
      <CFormLabel htmlFor={id}>{label}</CFormLabel>
      <CInputGroup size="sm" className="inset-control">
        <ProductLookupActions id={id} value={value} selectedId={selectedId} onCreated={onCreated} />
        <CFormInput
          id={id}
          ref={inputRef}
          value={value}
          placeholder={placeholder}
          autoFocus
          onChange={event => onChange(event.target.value)}
          onKeyDown={handleKeyDown}
        />
      </CInputGroup>
    </div>
  );
}
