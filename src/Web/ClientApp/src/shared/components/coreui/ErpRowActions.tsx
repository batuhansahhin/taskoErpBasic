import { type ReactNode, useEffect, useLayoutEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { CButton } from '@coreui/react';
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

type MenuPosition = {
  top: number;
  left: number;
  ready: boolean;
};

export function ErpRowActions({ items, ariaLabel = 'Satır işlemleri' }: ErpRowActionsProps) {
  const [open, setOpen] = useState(false);
  const [pos, setPos] = useState<MenuPosition>({ top: 0, left: 0, ready: false });
  const triggerRef = useRef<HTMLButtonElement>(null);
  const menuRef = useRef<HTMLDivElement>(null);

  useLayoutEffect(() => {
    if (!open || !triggerRef.current || !menuRef.current) return;
    const triggerRect = triggerRef.current.getBoundingClientRect();
    const menuRect = menuRef.current.getBoundingClientRect();
    const margin = 8;
    const gap = 4;

    const spaceBelow = window.innerHeight - triggerRect.bottom - margin;
    const openUpward = spaceBelow < menuRect.height + gap && triggerRect.top > menuRect.height + gap;

    const top = openUpward
      ? Math.max(margin, triggerRect.top - menuRect.height - gap)
      : Math.min(window.innerHeight - menuRect.height - margin, triggerRect.bottom + gap);

    const left = Math.max(
      margin,
      Math.min(window.innerWidth - menuRect.width - margin, triggerRect.right - menuRect.width),
    );

    setPos({ top, left, ready: true });
  }, [open, items.length]);

  useEffect(() => {
    if (!open) return undefined;

    const handlePointerDown = (event: MouseEvent) => {
      const target = event.target as Node | null;
      if (triggerRef.current?.contains(target) || menuRef.current?.contains(target)) return;
      setOpen(false);
    };

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setOpen(false);
        triggerRef.current?.focus();
      }
    };

    const handleScrollOrResize = () => setOpen(false);

    document.addEventListener('mousedown', handlePointerDown);
    document.addEventListener('keydown', handleKeyDown);
    window.addEventListener('scroll', handleScrollOrResize, true);
    window.addEventListener('resize', handleScrollOrResize);
    return () => {
      document.removeEventListener('mousedown', handlePointerDown);
      document.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('scroll', handleScrollOrResize, true);
      window.removeEventListener('resize', handleScrollOrResize);
    };
  }, [open]);

  const toggle = () => {
    setOpen(current => {
      if (!current) setPos(prev => ({ ...prev, ready: false }));
      return !current;
    });
  };

  return (
    <div className="tasko-row-actions-menu" onClick={event => event.stopPropagation()}>
      <CButton
        ref={triggerRef}
        type="button"
        color="light"
        size="sm"
        className="tasko-dots-btn"
        aria-label={ariaLabel}
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={toggle}
      >
        <MoreHorizontal size={16} aria-hidden="true" />
      </CButton>

      {open && createPortal(
        <div
          ref={menuRef}
          role="menu"
          className="dropdown-menu show tasko-row-dropdown tasko-row-portal-menu"
          style={{
            top: `${pos.top}px`,
            left: `${pos.left}px`,
            visibility: pos.ready ? 'visible' : 'hidden',
          }}
        >
          {items.map(item => {
            if (item.type === 'divider') {
              return <hr key={item.key} className="dropdown-divider" />;
            }
            return (
              <button
                key={item.key}
                type="button"
                role="menuitem"
                disabled={item.disabled}
                className={item.danger ? 'dropdown-item text-danger' : 'dropdown-item'}
                onClick={() => {
                  setOpen(false);
                  item.onClick();
                }}
              >
                <span className="d-inline-flex align-items-center gap-2">
                  {item.icon}
                  <span>{item.label}</span>
                </span>
              </button>
            );
          })}
        </div>,
        document.body,
      )}
    </div>
  );
}
