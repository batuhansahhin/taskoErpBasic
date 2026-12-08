import type { KeyboardEvent, Ref } from 'react';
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
      <span className="lookup-caption">{label}</span>
      <div className="inset-control">
        <div className="inset-tools">
          <ProductLookupActions id={id} value={value} selectedId={selectedId} onCreated={onCreated} />
        </div>
        <input
          id={id}
          ref={inputRef}
          value={value}
          placeholder={placeholder}
          autoFocus
          onChange={event => onChange(event.target.value)}
          onKeyDown={handleKeyDown}
        />
      </div>
    </div>
  );
}
