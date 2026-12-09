import { type FormEvent, type ReactNode, useEffect, useMemo, useState } from 'react';
import {
  CAlert,
  CBadge,
  CButton,
  CCard,
  CCardFooter,
  CDropdown,
  CDropdownItem,
  CDropdownMenu,
  CDropdownToggle,
  COffcanvas,
  COffcanvasBody,
  COffcanvasHeader,
  COffcanvasTitle,
} from '@coreui/react';
import { ArrowLeft, ChevronRight, FileText, MoreVertical, SlidersHorizontal } from 'lucide-react';
import { type FormDisplayMode, useUiPreferences } from '../../../components/UiPreferencesContext';
import { ErpPageHeader } from './ErpPageHeader';
import { ErpStatusBadge } from './ErpStatusBadge';

export type ErpFormTab = {
  key: string;
  label: string;
  icon?: ReactNode;
  content: ReactNode;
};

export type ErpFormExtraAction = {
  key: string;
  label: string;
  icon?: ReactNode;
  disabled?: boolean;
  danger?: boolean;
  onClick: () => void;
};

type StatusTone = 'success' | 'info' | 'secondary' | 'warning' | 'danger';

type ErpFormShellProps = {
  visible: boolean;
  modeOverride?: FormDisplayMode;
  icon?: ReactNode;
  breadcrumb?: string[];
  title: string;
  subtitle?: string;
  codeBadge?: string;
  statusBadge?: { tone: StatusTone; label: string };
  summaryStrip?: ReactNode;
  error?: string;
  message?: string;
  generalTab?: ReactNode;
  detailTab?: ReactNode;
  tabs?: ErpFormTab[];
  activeTab?: string;
  onTabChange?: (key: string) => void;
  formId?: string;
  onSubmit?: (event: FormEvent) => void;
  onClose: () => void;
  saving?: boolean;
  saveLabel?: string;
  saveDisabled?: boolean;
  saveButtonId?: string;
  cancelLabel?: string;
  readOnly?: boolean;
  extraActions?: ErpFormExtraAction[];
};

export function ErpFormShell({
  visible,
  modeOverride,
  icon,
  breadcrumb,
  title,
  subtitle,
  codeBadge,
  statusBadge,
  summaryStrip,
  error,
  message,
  generalTab,
  detailTab,
  tabs,
  activeTab,
  onTabChange,
  formId,
  onSubmit,
  onClose,
  saving = false,
  saveLabel = 'Kaydet',
  saveDisabled = false,
  saveButtonId,
  cancelLabel = 'Vazgeç',
  readOnly = false,
  extraActions = [],
}: ErpFormShellProps) {
  const { formDisplayMode } = useUiPreferences();
  const mode = modeOverride ?? formDisplayMode;

  const resolvedTabs = useMemo<ErpFormTab[]>(() => {
    if (tabs && tabs.length > 0) return tabs;
    const built: ErpFormTab[] = [];
    if (generalTab !== undefined) {
      built.push({
        key: 'general',
        label: 'Genel Bilgiler',
        icon: <FileText size={15} aria-hidden="true" />,
        content: generalTab,
      });
    }
    if (detailTab !== undefined) {
      built.push({
        key: 'detail',
        label: 'Detay Bilgiler',
        icon: <SlidersHorizontal size={15} aria-hidden="true" />,
        content: detailTab,
      });
    }
    return built;
  }, [tabs, generalTab, detailTab]);

  const [internalTab, setInternalTab] = useState<string>(() => resolvedTabs[0]?.key ?? 'general');

  useEffect(() => {
    if (!visible) return;
    if (activeTab) return;
    if (!resolvedTabs.some(t => t.key === internalTab)) {
      setInternalTab(resolvedTabs[0]?.key ?? 'general');
    }
  }, [visible, activeTab, resolvedTabs, internalTab]);

  if (!visible) return null;

  const currentTabKey = activeTab ?? internalTab;
  const currentTab = resolvedTabs.find(t => t.key === currentTabKey) ?? resolvedTabs[0];

  const selectTab = (key: string) => {
    setInternalTab(key);
    onTabChange?.(key);
  };

  const actionBar = (
    <div className="tasko-form-footer-actions">
      <CButton
        type="button"
        size="sm"
        color="light"
        className="tasko-btn-outline"
        onClick={onClose}
      >
        {cancelLabel}
      </CButton>

      {extraActions.length > 0 && (
        <CDropdown alignment="end" direction="dropup">
          <CDropdownToggle
            size="sm"
            color="light"
            className="tasko-btn-outline d-inline-flex align-items-center gap-1"
            disabled={saving}
          >
            <MoreVertical size={14} aria-hidden="true" />
            <span>Diğer</span>
          </CDropdownToggle>
          <CDropdownMenu>
            {extraActions.map(action => (
              <CDropdownItem
                key={action.key}
                as="button"
                type="button"
                disabled={action.disabled || saving}
                className={action.danger ? 'text-danger' : undefined}
                onClick={action.onClick}
              >
                <span className="d-inline-flex align-items-center gap-2">
                  {action.icon}
                  <span>{action.label}</span>
                </span>
              </CDropdownItem>
            ))}
          </CDropdownMenu>
        </CDropdown>
      )}

      {!readOnly && (
        <CButton
          id={saveButtonId}
          type="submit"
          size="sm"
          color="primary"
          disabled={saving || saveDisabled}
        >
          {saving ? 'Kaydediliyor...' : saveLabel}
        </CButton>
      )}
    </div>
  );

  const tabBody = (
    <div className={resolvedTabs.length > 1 ? 'tasko-form-shell-grid' : 'tasko-form-shell-single'}>
      {resolvedTabs.length > 1 && (
        <nav className="tasko-form-tabs" aria-label="Form sekmeleri">
          {resolvedTabs.map(tab => (
            <button
              key={tab.key}
              type="button"
              className={tab.key === currentTab?.key ? 'tasko-form-tab-btn is-active' : 'tasko-form-tab-btn'}
              onClick={() => selectTab(tab.key)}
            >
              {tab.icon}
              <span>{tab.label}</span>
            </button>
          ))}
        </nav>
      )}
      <div className="tasko-form-body">
        {currentTab?.content}
      </div>
    </div>
  );

  const badges = (codeBadge || statusBadge) ? (
    <div className="d-inline-flex align-items-center gap-2 flex-wrap">
      {codeBadge && <CBadge color="secondary" className="font-monospace">{codeBadge}</CBadge>}
      {statusBadge && <ErpStatusBadge tone={statusBadge.tone} label={statusBadge.label} />}
    </div>
  ) : null;

  if (mode === 'drawer') {
    return (
      <COffcanvas
        placement="end"
        visible={visible}
        onHide={onClose}
        className="tasko-form-drawer"
      >
        <COffcanvasHeader className="border-bottom px-4 py-3">
          <div className="d-flex flex-column gap-1 me-3">
            {breadcrumb && breadcrumb.length > 0 && (
              <div className="tasko-form-breadcrumb">
                {breadcrumb.map((item, idx) => (
                  <span key={`${item}-${idx}`} className="d-inline-flex align-items-center gap-1">
                    {idx > 0 && <ChevronRight size={12} aria-hidden="true" />}
                    <span>{item}</span>
                  </span>
                ))}
              </div>
            )}
            <div className="d-flex align-items-center gap-2 flex-wrap">
              <COffcanvasTitle className="fs-6 fw-bold mb-0">{title}</COffcanvasTitle>
              {badges}
            </div>
            {subtitle && <small className="text-body-secondary">{subtitle}</small>}
          </div>
          <button type="button" className="btn-close ms-auto" aria-label="Kapat" onClick={onClose} />
        </COffcanvasHeader>

        <COffcanvasBody className="p-0 d-flex flex-column overflow-hidden">
          {resolvedTabs.length > 1 && (
            <nav className="tasko-form-drawer-tabs" aria-label="Form sekmeleri">
              {resolvedTabs.map(tab => (
                <button
                  key={tab.key}
                  type="button"
                  className={tab.key === currentTab?.key ? 'tasko-form-drawer-tab-btn is-active' : 'tasko-form-drawer-tab-btn'}
                  onClick={() => selectTab(tab.key)}
                >
                  {tab.icon}
                  <span>{tab.label}</span>
                </button>
              ))}
            </nav>
          )}
          <form
            id={formId}
            onSubmit={onSubmit}
            className="d-flex flex-column flex-grow-1 overflow-hidden tasko-calm-form"
          >
            <div className="tasko-form-drawer-body d-flex flex-column gap-3">
              {summaryStrip}
              {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}
              {message && <CAlert color="success" className="mb-0 py-2 small">{message}</CAlert>}
              <div className="tasko-form-body">
                {currentTab?.content}
              </div>
            </div>
            <div className="tasko-form-footer border-top px-4 py-2">
              {actionBar}
            </div>
          </form>
        </COffcanvasBody>
      </COffcanvas>
    );
  }

  return (
    <div className="d-flex flex-column gap-3">
      {breadcrumb && breadcrumb.length > 0 && (
        <div className="tasko-form-breadcrumb">
          {breadcrumb.map((item, idx) => (
            <span key={`${item}-${idx}`} className="d-inline-flex align-items-center gap-1">
              {idx > 0 && <ChevronRight size={12} aria-hidden="true" />}
              <span>{item}</span>
            </span>
          ))}
        </div>
      )}

      <ErpPageHeader
        icon={icon}
        title={title}
        subtitle={subtitle}
        actions={(
          <div className="d-inline-flex align-items-center gap-2 flex-wrap">
            {badges}
            <CButton
              type="button"
              size="sm"
              color="light"
              className="tasko-btn-outline"
              onClick={onClose}
            >
              <ArrowLeft size={14} aria-hidden="true" />
              <span>Listeye Dön</span>
            </CButton>
          </div>
        )}
      />

      {summaryStrip}
      {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0 py-2 small">{message}</CAlert>}

      <CCard className="tasko-cui-card tasko-form-shell-card tasko-calm-form">
        <form id={formId} onSubmit={onSubmit}>
          <div className="p-3">
            {tabBody}
          </div>
          <CCardFooter className="tasko-form-footer bg-transparent border-top px-3 py-2">
            {actionBar}
          </CCardFooter>
        </form>
      </CCard>
    </div>
  );
}
