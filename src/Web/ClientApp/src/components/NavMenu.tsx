import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import {
  CAvatar,
  CBadge,
  CContainer,
  CDropdown,
  CDropdownDivider,
  CDropdownHeader,
  CDropdownItem,
  CDropdownMenu,
  CDropdownToggle,
  CHeader,
  CHeaderNav,
  CHeaderToggler,
} from '@coreui/react';
import { Bell, Building2, ChevronDown, LogOut, Maximize2, PanelLeftClose, PanelLeftOpen, PanelRight, User } from 'lucide-react';
import { useAuth } from './api-authorization/AuthContext';
import { ThemeToggle } from './ThemeToggle';
import { useUiPreferences } from './UiPreferencesContext';
import { getCompanyProfile } from '../features/company/api/companyApi';
import { loadMenuBadges } from '../app/menuState';
import { panelPath } from '../app/surfaces';

function getInitials(email: string) {
  if (!email) return 'TK';
  const name = email.split('@')[0] || 'TK';
  const parts = name.split(/[._-]+/).filter(Boolean);
  if (parts.length >= 2) {
    return `${parts[0][0]}${parts[1][0]}`.toUpperCase();
  }
  return name.slice(0, 2).toUpperCase();
}

function getDisplayName(email: string) {
  if (!email) return 'Kullanıcı';
  const local = email.split('@')[0] || email;
  return local
    .split(/[._-]+/)
    .filter(Boolean)
    .map(part => part.charAt(0).toUpperCase() + part.slice(1))
    .join(' ');
}

type NavMenuProps = {
  collapsed?: boolean;
  onToggleCollapse?: () => void;
};

export function NavMenu({ collapsed = false, onToggleCollapse }: NavMenuProps = {}) {
  const { isAuthenticated, email, roles, isAdmin, logout } = useAuth();
  const { formDisplayMode, toggleFormDisplayMode } = useUiPreferences();
  const navigate = useNavigate();
  const [companyName, setCompanyName] = useState('Tasko');
  const [badges, setBadges] = useState({ siparisler: 0, loglar: 0 });

  useEffect(() => {
    if (!isAuthenticated) {
      setCompanyName('Tasko');
      return;
    }

    const load = () => {
      getCompanyProfile()
        .then(profile => setCompanyName(profile.name || 'Tasko'))
        .catch(() => setCompanyName('Tasko'));
    };
    load();
    const onChange = (event: Event) => {
      const detail = event instanceof CustomEvent ? event.detail : null;
      setCompanyName(typeof detail === 'string' && detail ? detail : 'Tasko');
    };
    window.addEventListener('tasko-company', onChange);
    return () => window.removeEventListener('tasko-company', onChange);
  }, [isAuthenticated]);

  useEffect(() => {
    if (!isAuthenticated) return;
    let stop = false;
    const refresh = () => {
      loadMenuBadges()
        .then(next => { if (!stop) setBadges(next); })
        .catch(() => { if (!stop) setBadges({ siparisler: 0, loglar: 0 }); });
    };
    refresh();
    const timer = window.setInterval(refresh, 25000);
    window.addEventListener('tasko-menu-badges', refresh);
    return () => {
      stop = true;
      window.clearInterval(timer);
      window.removeEventListener('tasko-menu-badges', refresh);
    };
  }, [isAuthenticated]);

  const handleLogout = async () => {
    await logout();
    navigate(panelPath('/login'));
  };

  const totalNotif = (badges.siparisler || 0) + (badges.loglar || 0);
  const displayName = getDisplayName(email);
  const primaryRole = roles[0] || 'Personel';

  return (
    <CHeader position="sticky" className="tasko-cui-header">
      <CContainer fluid>
        <div className="d-flex align-items-center">
          {onToggleCollapse && (
            <CHeaderToggler
              id="menu-collapse"
              aria-pressed={collapsed}
              aria-label={collapsed ? 'Menüyü genişlet' : 'Menüyü daralt'}
              title={collapsed ? 'Menüyü genişlet' : 'Menüyü daralt'}
              onClick={onToggleCollapse}
            >
              {collapsed ? <PanelLeftOpen size={18} /> : <PanelLeftClose size={18} />}
            </CHeaderToggler>
          )}
          <Link id="company-brand" className="tasko-header-company" to={panelPath()}>
            {companyName}
          </Link>
        </div>

        <CHeaderNav className="tasko-header-actions">
          <CDropdown variant="nav-item" placement="bottom-end">
            <CDropdownToggle caret={false} className="tasko-bell-toggle" aria-label="Bildirimler">
              <Bell size={18} />
              {totalNotif > 0 && (
                <CBadge color="danger" shape="rounded-pill" className="tasko-bell-badge">
                  {totalNotif > 99 ? '99+' : totalNotif}
                </CBadge>
              )}
            </CDropdownToggle>
            <CDropdownMenu>
              <CDropdownHeader className="fw-semibold">
                Bildirimler {totalNotif > 0 ? `(${totalNotif})` : ''}
              </CDropdownHeader>
              <CDropdownItem as={Link} to={panelPath('/pazaryeri/siparisler')}>
                <span>Bekleyen siparişler</span>
                <CBadge color="primary" shape="rounded-pill">{badges.siparisler || 0}</CBadge>
              </CDropdownItem>
              {isAdmin && (
                <CDropdownItem as={Link} to={panelPath('/sistem/loglar')}>
                  <span>Sistem işlem kayıtları</span>
                  <CBadge color="secondary" shape="rounded-pill">{badges.loglar || 0}</CBadge>
                </CDropdownItem>
              )}
            </CDropdownMenu>
          </CDropdown>

          <ThemeToggle />

          {isAuthenticated ? (
            <CDropdown variant="nav-item" placement="bottom-end">
              <CDropdownToggle caret={false} className="tasko-user-toggle">
                <CAvatar color="primary" textColor="white" size="sm">
                  {getInitials(email)}
                </CAvatar>
                <span className="tasko-user-meta">
                  <strong>{displayName}</strong>
                  <small>{primaryRole}</small>
                </span>
                <ChevronDown size={14} aria-hidden="true" />
              </CDropdownToggle>
              <CDropdownMenu>
                <CDropdownHeader>
                  <div className="fw-semibold">{displayName}</div>
                  <small className="text-body-secondary">{email || 'Oturum açık'}</small>
                </CDropdownHeader>
                {isAdmin && (
                  <CDropdownItem as={Link} to={panelPath('/firma')}>
                    <span className="d-inline-flex align-items-center gap-2">
                      <Building2 size={15} aria-hidden="true" /> Firma Tanımları
                    </span>
                  </CDropdownItem>
                )}
                {isAdmin && (
                  <CDropdownItem as={Link} to={panelPath('/sistem/personel')}>
                    <span className="d-inline-flex align-items-center gap-2">
                      <User size={15} aria-hidden="true" /> Personel & Yetkiler
                    </span>
                  </CDropdownItem>
                )}
                <CDropdownDivider />
                <CDropdownItem
                  as="button"
                  type="button"
                  className="d-flex align-items-center justify-content-between gap-3"
                  onClick={toggleFormDisplayMode}
                >
                  <span className="d-inline-flex align-items-center gap-2">
                    {formDisplayMode === 'drawer' ? <PanelRight size={15} aria-hidden="true" /> : <Maximize2 size={15} aria-hidden="true" />}
                    <span>Form Açılış Modu</span>
                  </span>
                  <CBadge color="primary" shape="rounded-pill">
                    {formDisplayMode === 'drawer' ? 'Yandan Panel' : 'Tam Sayfa'}
                  </CBadge>
                </CDropdownItem>
                <CDropdownDivider />
                <CDropdownItem as="button" type="button" className="text-danger" onClick={handleLogout}>
                  <span className="d-inline-flex align-items-center gap-2">
                    <LogOut size={15} aria-hidden="true" /> Çıkış Yap
                  </span>
                </CDropdownItem>
              </CDropdownMenu>
            </CDropdown>
          ) : (
            <Link className="nav-link" to={panelPath('/login')}>Giriş Yap</Link>
          )}
        </CHeaderNav>
      </CContainer>
    </CHeader>
  );
}
