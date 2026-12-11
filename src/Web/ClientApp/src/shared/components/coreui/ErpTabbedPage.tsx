import type { ReactNode } from 'react';
import { useSearchParams } from 'react-router-dom';
import { CNav, CNavItem, CNavLink } from '@coreui/react';
import { useAuth } from '../../../components/api-authorization/AuthContext';

export type ErpPageTab = {
  id: string;
  title: string;
  roles?: string[];
  content: ReactNode;
};

/**
 * Birden fazla mevcut ekranı tek menü öğesinde sekmeyle gösterir. Seçili sekme `?sekme=` adresindedir;
 * eski rotalar bu adrese yönlenir. Kullanıcının rolüne açık olmayan sekme görünmez.
 */
export function ErpTabbedPage({ tabs, label }: { tabs: ErpPageTab[]; label: string }) {
  const { canAccess } = useAuth();
  const [params, setParams] = useSearchParams();
  const visible = tabs.filter(tab => canAccess(tab.roles));
  const active = visible.find(tab => tab.id === params.get('sekme')) ?? visible[0];
  if (!active) return null;

  const select = (id: string) => {
    const next = new URLSearchParams(params);
    if (id === visible[0]?.id) next.delete('sekme');
    else next.set('sekme', id);
    setParams(next, { replace: true });
  };

  return (
    <div className="d-flex flex-column gap-3">
      {visible.length > 1 && (
        <CNav variant="underline" role="tablist" aria-label={label}>
          {visible.map(tab => (
            <CNavItem key={tab.id}>
              <CNavLink as="button" type="button" role="tab" aria-selected={tab.id === active.id} active={tab.id === active.id} onClick={() => select(tab.id)}>
                {tab.title}
              </CNavLink>
            </CNavItem>
          ))}
        </CNav>
      )}
      <div key={active.id}>{active.content}</div>
    </div>
  );
}
