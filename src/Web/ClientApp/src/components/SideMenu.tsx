import { useEffect, useMemo, useRef, useState } from 'react';
import type { LucideIcon } from 'lucide-react';
import { Link, NavLink, useLocation } from 'react-router-dom';
import {
  CBadge,
  CSidebar,
  CSidebarBrand,
  CSidebarFooter,
  CSidebarHeader,
  CSidebarNav,
} from '@coreui/react';
import {
  BarChart3,
  Building2,
  ChevronRight,
  FileText,
  Inbox,
  Layers,
  LayoutDashboard,
  Package,
  Search,
  Settings,
  ShoppingCart,
  Store,
  Wallet,
} from 'lucide-react';
import { type NavItem, filterNavByRoles, menuContains, menuFooter, navigation } from '../app/navigation';
import { loadMenuBadges, writeOpenGroup } from '../app/menuState';
import { panelPath } from '../app/surfaces';
import { useAuth } from './api-authorization/AuthContext';

const topIcons: Record<string, LucideIcon> = {
  LayoutDashboard,
  Package,
  Inbox,
  Store,
  Wallet,
  BarChart3,
  Building2,
  FileText,
  ShoppingCart,
  Settings,
};

function TopIcon({ name }: { name?: string }) {
  const Glyph = name ? topIcons[name] : undefined;
  if (!Glyph) return null;
  return <Glyph size={16} strokeWidth={2} aria-hidden="true" />;
}

function matches(text: string, query: string) {
  return text.toLocaleLowerCase('tr-TR').includes(query);
}

function filterNodeByQuery(node: NavItem, needle: string): NavItem | null {
  if (!needle) return node;
  if (matches(node.title, needle)) return node;
  if (!node.children) return null;
  const children = node.children
    .map(child => filterNodeByQuery(child, needle))
    .filter((child): child is NavItem => child !== null);
  return children.length ? { ...node, children } : null;
}

function MenuLink({ node, badge, showIcon = false }: { node: NavItem; badge: number; showIcon?: boolean }) {
  const content = (
    <>
      {showIcon && <TopIcon name={node.icon} />}
      <span className="nav-label-text">{node.title}</span>
      {badge > 0 && (
        <CBadge color="primary" shape="rounded-pill" className="tasko-nav-badge">
          {badge}
        </CBadge>
      )}
    </>
  );

  if (node.href) {
    return (
      <a className="nav-link" href={node.href} target="_blank" rel="noreferrer">
        {content}
        <span className="tasko-nav-external" aria-hidden="true">↗</span>
      </a>
    );
  }

  return (
    <NavLink
      to={node.to ?? ''}
      end
      className={({ isActive }) => (isActive ? 'nav-link active' : 'nav-link')}
    >
      {content}
    </NavLink>
  );
}

type SideMenuProps = {
  narrow?: boolean;
  visible?: boolean;
  onVisibleChange?: (visible: boolean) => void;
  onExpand?: () => void;
};

type MenuBadges = Record<string, number>;

export function SideMenu({ narrow = false, visible = true, onVisibleChange, onExpand }: SideMenuProps = {}) {
  const { pathname } = useLocation();
  const { canAccess } = useAuth();
  const items = useMemo(
    () => filterNavByRoles(navigation(import.meta.env.DEV), canAccess),
    [canAccess],
  );
  const footer = useMemo(() => filterNavByRoles(menuFooter(), canAccess), [canAccess]);
  const searchRef = useRef<HTMLInputElement>(null);

  const activeGroup = useMemo(
    () => items.find(group => menuContains(group, pathname))?.id ?? null,
    [items, pathname],
  );
  const activeSubGroup = useMemo(
    () => items
      .flatMap(group => group.children ?? [])
      .find(child => child.children && menuContains(child, pathname))?.id ?? null,
    [items, pathname],
  );

  const [query, setQuery] = useState('');
  const [openId, setOpenId] = useState<string | null>(() => activeGroup);
  const [openSubId, setOpenSubId] = useState<string | null>(() => activeSubGroup);
  const [focusSearch, setFocusSearch] = useState(false);
  const [badges, setBadges] = useState<MenuBadges>({ siparisler: 0, loglar: 0 });

  useEffect(() => {
    setOpenId(activeGroup);
    if (activeGroup) writeOpenGroup(activeGroup);
    setOpenSubId(activeSubGroup);
  }, [pathname, activeGroup, activeSubGroup]);

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
        event.preventDefault();
        if (narrow && onExpand) {
          onExpand();
          setFocusSearch(true);
          return;
        }
        searchRef.current?.focus();
        searchRef.current?.select();
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [narrow, onExpand]);

  useEffect(() => {
    if (!focusSearch || narrow) return;
    searchRef.current?.focus();
    searchRef.current?.select();
    setFocusSearch(false);
  }, [focusSearch, narrow]);

  useEffect(() => {
    let stop = false;
    const refresh = () => {
      loadMenuBadges()
        .then(next => { if (!stop) setBadges(next); })
        .catch(() => { if (!stop) setBadges({ siparisler: 0, loglar: 0 }); });
    };
    refresh();
    const timer = window.setInterval(refresh, 20000);
    window.addEventListener('tasko-menu-badges', refresh);
    return () => {
      stop = true;
      window.clearInterval(timer);
      window.removeEventListener('tasko-menu-badges', refresh);
    };
  }, []);

  const needle = query.trim().toLocaleLowerCase('tr-TR');
  const visibleItems = useMemo(
    () => items
      .map(group => filterNodeByQuery(group, needle))
      .filter((group): group is NavItem => group !== null),
    [items, needle],
  );

  const toggleGroup = (id: string) => {
    if (narrow && onExpand) {
      onExpand();
      setOpenId(id);
      writeOpenGroup(id);
      return;
    }
    const next = openId === id ? null : id;
    setOpenId(next);
    writeOpenGroup(next);
  };

  const toggleSubGroup = (id: string) => {
    setOpenSubId(current => (current === id ? null : id));
  };

  const renderLevel2 = (children: NavItem[]) => children.map(child => {
    if (child.children) {
      const subOpen = Boolean(needle) || openSubId === child.id;
      return (
        <li key={child.id} className={subOpen ? 'nav-group nav-subgroup show' : 'nav-group nav-subgroup'}>
          <button
            type="button"
            className="nav-group-toggle nav-subgroup-toggle"
            aria-expanded={subOpen}
            onClick={() => toggleSubGroup(child.id)}
          >
            <span className="nav-label-text">{child.title}</span>
            <ChevronRight size={13} className="nav-chevron" aria-hidden="true" />
          </button>
          {subOpen && (
            <ul className="nav-group-items level-3">
              {child.children.map(leaf => (
                <li key={leaf.id} className="nav-item">
                  <MenuLink node={leaf} badge={badges[leaf.id] || 0} />
                </li>
              ))}
            </ul>
          )}
        </li>
      );
    }

    return (
      <li key={child.id} className="nav-item">
        <MenuLink node={child} badge={badges[child.id] || 0} />
      </li>
    );
  });

  return (
    <CSidebar
      position="fixed"
      narrow={narrow}
      visible={visible}
      onVisibleChange={onVisibleChange}
      className="tasko-cui-sidebar"
      aria-label="Menü ağacı"
    >
      <CSidebarHeader>
        <CSidebarBrand as={Link} to={panelPath()}>
          <span className="tasko-brand-icon" aria-hidden="true">
            <Layers size={18} strokeWidth={2.4} />
          </span>
          <span className="tasko-brand-text">
            <strong>Tasko</strong>
            <small>ERP Basic</small>
          </span>
        </CSidebarBrand>
      </CSidebarHeader>

      <div className="tasko-sidebar-search">
        <label className="search-box">
          <Search size={14} aria-hidden="true" />
          <input
            id="menu-search"
            ref={searchRef}
            value={query}
            placeholder="Sayfa ara (Ctrl+K)"
            aria-label="Sayfa ara"
            aria-keyshortcuts="Control+K"
            onChange={event => setQuery(event.target.value)}
          />
          {query && (
            <button
              id="menu-search-clear"
              type="button"
              className="search-clear"
              aria-label="Temizle"
              onClick={() => setQuery('')}
            >
              ×
            </button>
          )}
        </label>
      </div>

      <CSidebarNav>
        {visibleItems.map(group => {
          const open = Boolean(needle) || openId === group.id;
          return (
            <li key={group.id} className={open && !narrow ? 'nav-group show' : 'nav-group'}>
              <button
                type="button"
                className="nav-group-toggle"
                aria-expanded={open}
                title={narrow ? group.title : undefined}
                onClick={() => toggleGroup(group.id)}
              >
                <span className="nav-group-label">
                  <TopIcon name={group.icon} />
                  <span className="nav-label-text">{group.title}</span>
                </span>
                <ChevronRight size={14} className="nav-chevron" aria-hidden="true" />
              </button>
              {open && !narrow && (
                <ul className="nav-group-items level-2">
                  {renderLevel2(group.children ?? [])}
                </ul>
              )}
            </li>
          );
        })}
        {needle && visibleItems.length === 0 && (
          <li className="nav-item">
            <span className="nav-link disabled">Sayfa bulunamadı</span>
          </li>
        )}
      </CSidebarNav>

      <CSidebarFooter>
        {footer.length > 0 && (
          <div className="tasko-sidebar-shortcuts">
            {footer.map(node => {
              if (needle && !matches(node.title, needle)) return null;
              return <MenuLink key={node.id} node={node} badge={0} showIcon />;
            })}
          </div>
        )}
        <div className="tasko-server-status" aria-live="polite">
          <span className="status-left">
            <span className="status-dot" aria-hidden="true" />
            <span className="status-label">Sunucuya bağlı</span>
          </span>
          <small className="status-version">v1.0</small>
        </div>
      </CSidebarFooter>
    </CSidebar>
  );
}
