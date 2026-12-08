import type { ReactNode } from 'react';

type ErpPageHeaderProps = {
  icon: ReactNode;
  title: string;
  subtitle?: string;
  actions?: ReactNode;
};

export function ErpPageHeader({ icon, title, subtitle, actions }: ErpPageHeaderProps) {
  return (
    <header className="tasko-page-header">
      <div className="tasko-page-header-left">
        <span className="tasko-page-header-icon" aria-hidden="true">
          {icon}
        </span>
        <div>
          <h2 className="mb-0">{title}</h2>
          {subtitle && <small className="text-body-secondary">{subtitle}</small>}
        </div>
      </div>
      {actions && <div className="tasko-page-header-actions">{actions}</div>}
    </header>
  );
}
