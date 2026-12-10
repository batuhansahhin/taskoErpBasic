import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ArrowRight, ListChecks } from 'lucide-react';
import { panelPath } from '../../app/surfaces';
import { errorText } from '../../shared/api/httpClient';
import { ErpListView, ErpStatusBadge, type ErpListColumn } from '../../shared/components/coreui';
import { getSetupProgress, type SetupProgress, type SetupStep } from './api/setupApi';

function statusOf(step: SetupStep): { tone: 'success' | 'warning' | 'secondary' | 'danger'; label: string } {
  if (step.outOfOrder) return { tone: 'warning', label: 'Sıra dışı' };
  if (step.isDone) return { tone: 'success', label: 'Tamam' };
  if (step.isOptional) return { tone: 'secondary', label: 'İsteğe bağlı' };
  return { tone: 'danger', label: 'Eksik' };
}

function matches(step: SetupStep, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [step.title, step.description, step.summary].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

/** Sprint 10.2: kurulum sihirbazı — adımlar erp-po kurulum sırasındadır. */
export function SetupPage() {
  const navigate = useNavigate();
  const [progress, setProgress] = useState<SetupProgress | null>(null);
  const [search, setSearch] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    getSetupProgress().then(setProgress).catch(reason => setError(errorText(reason)));
  }, []);

  const columns: ErpListColumn<SetupStep>[] = [
    { key: 'order', label: 'Sıra', locked: true, sortValue: row => row.order, render: row => row.order },
    { key: 'title', label: 'Adım', locked: true, sortValue: row => row.title, render: row => <strong>{row.title}</strong> },
    {
      key: 'status',
      label: 'Durum',
      sortValue: row => statusOf(row).label,
      exportValue: row => statusOf(row).label,
      render: row => <ErpStatusBadge {...statusOf(row)} />,
    },
    { key: 'summary', label: 'Kayıtlar', render: row => row.summary },
    { key: 'description', label: 'Ne yapılır', render: row => <span className="text-body-secondary small">{row.description}</span> },
  ];

  const message = progress
    ? progress.isComplete
      ? 'Kurulum tamam: tüm zorunlu adımlar yapıldı.'
      : `${progress.completedSteps} / ${progress.requiredSteps} zorunlu adım tamam. Adımları sırayla yapın.`
    : '';

  return (
    <ErpListView
      storageKey="setupSteps"
      tableId="setup-steps"
      searchId="setup-search"
      icon={<ListChecks size={20} strokeWidth={2.1} />}
      title="Kurulum"
      subtitle="Firma → personel → kart → depo ve devir → cari ve bakiyeler → kasa/banka → ilk alım → ilk satış → e-belge"
      error={[error, ...(progress?.warnings ?? [])].filter(Boolean).join(' ')}
      message={message}
      searchValue={search}
      searchPlaceholder="Adım ara..."
      onSearchChange={setSearch}
      columns={columns}
      rows={(progress?.steps ?? []).filter(step => matches(step, search.trim()))}
      rowKey={row => row.key}
      emptyText="Kayıt yok."
      disableExport
      rowActions={row => [
        {
          key: 'open',
          label: 'Ekrana Git',
          icon: <ArrowRight size={14} aria-hidden="true" />,
          onClick: () => navigate(panelPath(row.path)),
        },
      ]}
    />
  );
}
