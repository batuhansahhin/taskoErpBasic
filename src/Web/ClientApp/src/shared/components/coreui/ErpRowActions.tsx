import type { ReactNode } from 'react';
import {
  CDropdown,
  CDropdownDivider,
  CDropdownItem,
  CDropdownMenu,
  CDropdownToggle,
} from '@coreui/react';
import { MoreHorizontal } from 'lucide-react';

export type ErpRowActionItem =
  | {
      type?: 'item';
      key: string;
      label: string;
      icon?: ReactNode;
      danger?: boolean;
      disabled?: boolean;
      onClick: () => void;
    }
  | {
      type: 'divider';
      key: string;
    };

type ErpRowActionsProps = {
  items: ErpRowActionItem[];
  ariaLabel?: string;
};

export function ErpRowActions({ items, ariaLabel = 'Satır işlemleri' }: ErpRowActionsProps) {
  return (
    <div className="tasko-row-actions-menu" onClick={event => event.stopPropagation()}>
      <CDropdown alignment="end" direction="dropstart">
        <CDropdownToggle
          caret={false}
          color="light"
          size="sm"
          className="tasko-dots-btn"
          aria-label={ariaLabel}
        >
          <MoreHorizontal size={16} aria-hidden="true" />
        </CDropdownToggle>
        <CDropdownMenu className="tasko-row-dropdown">
          {items.map(item => {
            if (item.type === 'divider') {
              return <CDropdownDivider key={item.key} />;
            }
            return (
              <CDropdownItem
                key={item.key}
                as="button"
                type="button"
                disabled={item.disabled}
                className={item.danger ? 'text-danger' : undefined}
                onClick={item.onClick}
              >
                <span className="d-inline-flex align-items-center gap-2">
                  {item.icon}
                  <span>{item.label}</span>
                </span>
              </CDropdownItem>
            );
          })}
        </CDropdownMenu>
      </CDropdown>
    </div>
  );
}
