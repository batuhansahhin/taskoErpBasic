import { useState, type ReactNode } from 'react';
import { CContainer, CFooter } from '@coreui/react';
import { Layers } from 'lucide-react';
import { useLocation } from 'react-router-dom';
import { NavMenu } from '../components/NavMenu';
import { SideMenu } from '../components/SideMenu';
import { readCollapsed, writeCollapsed } from './menuState';
import { isBareShellPath, isPanelAuthPath, isPanelPath } from './surfaces';

export function AppLayout({ children }: { children: ReactNode }) {
  const { pathname } = useLocation();
  const bare = isBareShellPath(pathname);
  const showPanelChrome = isPanelPath(pathname) && !isPanelAuthPath(pathname);
  const [sidebarNarrow, setSidebarNarrow] = useState<boolean>(() => readCollapsed());
  const [sidebarVisible, setSidebarVisible] = useState<boolean>(true);

  const toggleSidebar = () => {
    if (window.innerWidth < 992) {
      setSidebarVisible(v => !v);
      return;
    }
    setSidebarNarrow(current => {
      const next = !current;
      writeCollapsed(next);
      return next;
    });
  };

  if (!showPanelChrome) {
    return (
      <div className={bare ? 'app-shell app-shell-bare' : 'app-shell'}>
        <main>{children}</main>
      </div>
    );
  }

  return (
    <div className="tasko-cui-shell">
      <SideMenu
        narrow={sidebarNarrow}
        visible={sidebarVisible}
        onVisibleChange={setSidebarVisible}
        onExpand={() => {
          setSidebarNarrow(false);
          writeCollapsed(false);
        }}
      />
      <div className="wrapper tasko-cui-wrapper">
        <NavMenu collapsed={sidebarNarrow} onToggleCollapse={toggleSidebar} />
        <main className="body tasko-cui-body">
          <CContainer fluid>
            {children}
          </CContainer>
        </main>
        <CFooter className="tasko-cui-footer">
          <div className="tasko-footer-brand">
            <span className="tasko-footer-icon" aria-hidden="true">
              <Layers size={13} strokeWidth={2.4} />
            </span>
            <strong>Tasko</strong>
            <span>ERP Basic</span>
          </div>
          <small>© {new Date().getFullYear()} Tasko ERP Basic. Tüm hakları saklıdır.</small>
        </CFooter>
      </div>
    </div>
  );
}
