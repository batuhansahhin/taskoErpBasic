export function GiftPlaceholder() {
  return (
    <span className="store-photo-empty" aria-hidden="true">
      <svg viewBox="0 0 80 80" width="72" height="72">
        <rect x="14" y="34" width="52" height="32" rx="4" style={{ fill: 'var(--store-accent-soft)', stroke: 'var(--store-accent)' }} strokeWidth="2" />
        <rect x="10" y="26" width="60" height="12" rx="3" style={{ fill: 'var(--store-paper)', stroke: 'var(--store-accent)' }} strokeWidth="2" />
        <path d="M40 26v40M28 26c-6 0-10-6-6-11 6 2 12 7 18 11 6-4 12-9 18-11 4 5 0 11-6 11" fill="none" style={{ stroke: 'var(--store-accent)' }} strokeWidth="2" strokeLinecap="round" />
      </svg>
    </span>
  );
}
