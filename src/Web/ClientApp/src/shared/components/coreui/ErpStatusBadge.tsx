import { CBadge } from '@coreui/react';

type BadgeTone = 'success' | 'info' | 'secondary' | 'warning' | 'danger';

type ErpStatusBadgeProps = {
  tone: BadgeTone;
  label: string;
};

export function ErpStatusBadge({ tone, label }: ErpStatusBadgeProps) {
  return (
    <CBadge
      shape="rounded-pill"
      className={`tasko-status-badge tone-${tone}`}
    >
      <span className="status-dot" aria-hidden="true" />
      <span>{label}</span>
    </CBadge>
  );
}
