import { CButton, CCard, CCardBody, CCardHeader } from '@coreui/react';
import { Maximize2, Monitor, Moon, PanelRight, Sun } from 'lucide-react';
import type { ReactNode } from 'react';
import { ErpPageHeader } from '../../shared/components/coreui';
import { type ThemeMode, useTheme } from '../../components/ThemeContext';
import { type FormDisplayMode, useUiPreferences } from '../../components/UiPreferencesContext';

function Choice({ active, onClick, icon, label, id }: { active: boolean; onClick: () => void; icon: ReactNode; label: string; id: string }) {
  return (
    <CButton
      id={id}
      type="button"
      size="sm"
      color={active ? 'primary' : 'light'}
      className={active ? undefined : 'tasko-btn-outline'}
      aria-pressed={active}
      onClick={onClick}
    >
      <span className="me-1" aria-hidden="true">{icon}</span>
      {label}
    </CButton>
  );
}

/** Kişisel tercih: bu tarayıcıda saklanır, sunucuya gitmez; tüm personel kullanır. */
export function AppearancePage() {
  const { theme, setTheme } = useTheme();
  const { formDisplayMode, setFormDisplayMode } = useUiPreferences();

  const themes: { value: ThemeMode; label: string; icon: ReactNode }[] = [
    { value: 'light', label: 'Açık', icon: <Sun size={14} /> },
    { value: 'dark', label: 'Koyu', icon: <Moon size={14} /> },
    { value: 'auto', label: 'Sistem (Otomatik)', icon: <Monitor size={14} /> },
  ];
  const modes: { value: FormDisplayMode; label: string; icon: ReactNode }[] = [
    { value: 'page', label: 'Tam Sayfa', icon: <Maximize2 size={14} /> },
    { value: 'drawer', label: 'Yandan Panel', icon: <PanelRight size={14} /> },
  ];

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader title="Görünüm ve Erişilebilirlik" subtitle="Size özel ekran tercihleri; bu tarayıcıda saklanır ve hemen uygulanır" />

      <CCard className="tasko-cui-card">
        <CCardHeader className="bg-transparent">
          <h3 className="h6 fw-bold mb-0">Tema</h3>
          <small className="text-body-secondary">Üst bardaki düğme Açık ve Koyu arasında geçer; "Sistem" işletim sisteminizin temasını izler.</small>
        </CCardHeader>
        <CCardBody>
          <div className="d-flex flex-wrap gap-2" role="group" aria-label="Tema seçimi">
            {themes.map(item => (
              <Choice key={item.value} id={`ui-pref-theme-${item.value}`} active={theme === item.value} onClick={() => setTheme(item.value)} icon={item.icon} label={item.label} />
            ))}
          </div>
        </CCardBody>
      </CCard>

      <CCard className="tasko-cui-card">
        <CCardHeader className="bg-transparent">
          <h3 className="h6 fw-bold mb-0">Form açılış modu</h3>
          <small className="text-body-secondary">"+ Yeni" ve "İncele / Değiştir" formlarının nasıl açılacağı.</small>
        </CCardHeader>
        <CCardBody className="d-flex flex-column gap-2">
          <div className="d-flex flex-wrap gap-2" role="group" aria-label="Form açılış modu">
            {modes.map(item => (
              <Choice key={item.value} id={`ui-pref-form-${item.value}`} active={formDisplayMode === item.value} onClick={() => setFormDisplayMode(item.value)} icon={item.icon} label={item.label} />
            ))}
          </div>
          <small className="text-body-secondary">
            {formDisplayMode === 'page'
              ? 'Tam Sayfa: form listenin yerine açılır; geniş formlarda rahat çalışırsınız.'
              : 'Yandan Panel: form sağdan açılır, liste arkada görünür kalır.'}
          </small>
        </CCardBody>
      </CCard>
    </div>
  );
}
