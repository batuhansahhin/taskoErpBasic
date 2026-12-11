import { useMemo, useState } from 'react';
import { CBadge, CCard, CCardBody, CFormCheck, CFormInput, CNav, CNavItem, CNavLink } from '@coreui/react';
import { ChevronDown, ChevronRight, Info } from 'lucide-react';
import { type NavItem, navigation } from '../../app/navigation';
import { ErpPageHeader } from '../../shared/components/coreui';
import { STAFF_ROLES, type StaffMember } from './api/staffApi';
import { fullName, initials, roleDescriptions, roleLabels } from './staffFormat';

type Screen = { id: string; title: string; path: string; roles: string[] };
type ScreenGroup = { id: string; title: string; screens: Screen[] };

/** Menü ağacından ekran listesi: rol erişimi menüyle (ve API rol testleriyle) aynı kaynaktan gelir. */
function screenGroups(): ScreenGroup[] {
  const leaves = (items: NavItem[], trail: string[]): Screen[] =>
    items.flatMap(item => (item.children
      ? leaves(item.children, [...trail, item.title])
      : item.to ? [{ id: item.id, title: trail.length > 1 ? `${trail.slice(1).join(' / ')} / ${item.title}` : item.title, path: item.to, roles: item.roles ?? [] }] : []));
  return navigation(import.meta.env.DEV).map(group => ({ id: group.id, title: group.title, screens: leaves(group.children ?? [], [group.title]) }));
}

const opens = (screen: Screen, role: string) => screen.roles.length === 0 || screen.roles.includes(role);

export function StaffRolesTab({ staff }: { staff: StaffMember[] }) {
  const groups = useMemo(screenGroups, []);
  const total = groups.reduce((sum, group) => sum + group.screens.length, 0);
  const [role, setRole] = useState<string>('Administrator');
  const [tab, setTab] = useState<'permissions' | 'members'>('permissions');
  const [search, setSearch] = useState('');
  const [onlyOpen, setOnlyOpen] = useState(false);
  const [expanded, setExpanded] = useState<Set<string>>(() => new Set());

  const members = (key: string) => staff.filter(member => member.isActive && member.roles.includes(key));
  const openCount = (key: string) => groups.reduce((sum, group) => sum + group.screens.filter(screen => opens(screen, key)).length, 0);

  const needle = search.trim().toLocaleLowerCase('tr-TR');
  const autoExpand = needle.length > 0 || onlyOpen;
  const visibleGroups = groups
    .map(group => {
      const groupMatches = group.title.toLocaleLowerCase('tr-TR').includes(needle);
      const screens = group.screens
        .filter(screen => !onlyOpen || opens(screen, role))
        .filter(screen => !needle || groupMatches || screen.title.toLocaleLowerCase('tr-TR').includes(needle));
      return { ...group, screens };
    })
    .filter(group => group.screens.length > 0);

  const toggle = (id: string) =>
    setExpanded(current => {
      const next = new Set(current);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  const roleMembers = members(role);

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader title="Rol ve Yetkiler" subtitle="Dört sabit rolün açtığı ekranlar ve rol üyeleri; roller Personeller sekmesinden atanır" />
      <div className="row g-3">
        <div className="col-lg-4">
          <CCard className="tasko-cui-card h-100">
            <CCardBody className="d-flex flex-column gap-2">
              <div className="fw-semibold">Roller <span className="text-body-secondary">({STAFF_ROLES.length})</span></div>
              {STAFF_ROLES.map(key => {
                const count = openCount(key);
                return (
                  <button
                    key={key}
                    type="button"
                    id={`role-card-${key}`}
                    className={`text-start border rounded p-3 bg-transparent ${key === role ? 'border-primary bg-primary-subtle' : ''}`}
                    onClick={() => setRole(key)}
                  >
                    <div className="fw-semibold">{roleLabels[key]}</div>
                    <div className="small text-body-secondary">{roleDescriptions[key]}</div>
                    <div className="small text-body-secondary mt-1">
                      {members(key).length} kişi · {count === total ? 'Tüm ekranlar' : `${count} ekran`}
                    </div>
                  </button>
                );
              })}
            </CCardBody>
          </CCard>
        </div>
        <div className="col-lg-8">
          <CCard className="tasko-cui-card h-100">
            <CCardBody className="d-flex flex-column gap-3">
              <div>
                <h2 className="h5 mb-1">{roleLabels[role]}</h2>
                <div className="small text-body-secondary">{roleDescriptions[role]}</div>
              </div>
              <CNav variant="underline" role="tablist" aria-label="Rol sekmeleri">
                <CNavItem>
                  <CNavLink as="button" type="button" role="tab" aria-selected={tab === 'permissions'} active={tab === 'permissions'} onClick={() => setTab('permissions')}>Yetkiler</CNavLink>
                </CNavItem>
                <CNavItem>
                  <CNavLink as="button" type="button" role="tab" aria-selected={tab === 'members'} active={tab === 'members'} onClick={() => setTab('members')}>Personel ({roleMembers.length})</CNavLink>
                </CNavItem>
              </CNav>

              {tab === 'permissions' ? (
                <>
                  <div className="d-flex flex-wrap align-items-center gap-3">
                    <CFormInput id="role-screen-search" size="sm" style={{ maxWidth: 280 }} placeholder="Sayfa ara…" value={search} onChange={event => setSearch(event.target.value)} />
                    <CFormCheck id="role-only-open" label="Sadece açık olanlar" checked={onlyOpen} onChange={event => setOnlyOpen(event.target.checked)} />
                  </div>
                  <div className="d-flex flex-column gap-2" id="role-permission-groups">
                    {visibleGroups.length === 0 && <div className="small text-body-secondary">Eşleşen ekran yok.</div>}
                    {visibleGroups.map(group => {
                      const all = groups.find(item => item.id === group.id)?.screens ?? group.screens;
                      const open = all.filter(screen => opens(screen, role)).length;
                      const tone = open === 0 ? 'secondary' : open === all.length ? 'success' : 'warning';
                      const isOpen = autoExpand || expanded.has(group.id);
                      return (
                        <div key={group.id} className="border rounded">
                          <button type="button" className="w-100 d-flex align-items-center gap-2 p-3 bg-transparent border-0 text-start" aria-expanded={isOpen} onClick={() => toggle(group.id)}>
                            {isOpen ? <ChevronDown size={16} aria-hidden="true" /> : <ChevronRight size={16} aria-hidden="true" />}
                            <span className="fw-semibold flex-grow-1">{group.title}</span>
                            <CBadge color={tone} className="bg-opacity-25 text-body">{open}/{all.length} açık</CBadge>
                          </button>
                          {isOpen && (
                            <div className="border-top">
                              {group.screens.map(screen => (
                                <div key={screen.id} className="d-flex align-items-center justify-content-between px-3 py-2 border-bottom small">
                                  <span>{screen.title}</span>
                                  {opens(screen, role)
                                    ? <CBadge color="success" className="bg-opacity-25 text-success-emphasis">Açık</CBadge>
                                    : <CBadge color="secondary" className="bg-opacity-25 text-body-secondary">Kapalı</CBadge>}
                                </div>
                              ))}
                            </div>
                          )}
                        </div>
                      );
                    })}
                  </div>
                </>
              ) : (
                <div className="d-flex flex-column gap-2" id="role-members">
                  <div className="small text-body-secondary d-flex gap-2 align-items-start">
                    <Info size={14} className="mt-1 flex-shrink-0" aria-hidden="true" />
                    Bir personelin rollerini Personeller sekmesinde, personeli düzenlerken Rol alanından değiştirin. Pasif personel listelenmez.
                  </div>
                  {roleMembers.length === 0 && <div className="small text-body-secondary">Bu rolde personel bulunmuyor.</div>}
                  {roleMembers.map(member => (
                    <div key={member.id} className="d-flex align-items-center gap-2 border rounded p-2">
                      <span className="rounded bg-body-tertiary fw-semibold small d-inline-flex align-items-center justify-content-center" style={{ width: 32, height: 32 }}>{initials(member)}</span>
                      <div>
                        <div className="fw-semibold">{fullName(member)}</div>
                        <div className="small text-body-secondary">{[member.title, member.email].filter(Boolean).join(' · ')}</div>
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </CCardBody>
          </CCard>
        </div>
      </div>
    </div>
  );
}
