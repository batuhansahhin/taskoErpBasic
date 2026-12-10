import { http } from '../../../shared/api/httpClient';

/** Sprint 10.2: kurulum sihirbazı adımı. */
export type SetupStep = {
  order: number;
  key: string;
  title: string;
  description: string;
  /** Panel içi yol (örn. `/stok/kartlar`); `panelPath` ile açılır. */
  path: string;
  isDone: boolean;
  isOptional: boolean;
  summary: string;
  outOfOrder: boolean;
};

export type SetupProgress = {
  steps: SetupStep[];
  warnings: string[];
  completedSteps: number;
  requiredSteps: number;
  isComplete: boolean;
};

export function getSetupProgress() {
  return http<SetupProgress>('/api/Setup/progress');
}

/** Sprint 10.3: göç doğrulama — iç tutarlılık kontrolü. */
export type MigrationCheck = {
  key: string;
  title: string;
  passed: boolean;
  detail: string;
  items: string[];
};

export type MigrationChecks = {
  checks: MigrationCheck[];
  allPassed: boolean;
};

export type MigrationBalanceStatus = 'Equal' | 'Different' | 'Error';

export type MigrationBalanceRow = {
  rowNumber: number;
  kind: string;
  code: string;
  warehouse?: string | null;
  name?: string | null;
  expected?: number | null;
  actual?: number | null;
  difference: number;
  status: MigrationBalanceStatus;
  error?: string | null;
};

export type MigrationBalanceComparison = {
  rows: MigrationBalanceRow[];
  equalCount: number;
  differentCount: number;
  errorCount: number;
  matches: boolean;
};

export function getMigrationChecks() {
  return http<MigrationChecks>('/api/MigrationChecks');
}

export function compareMigrationBalances(file: File) {
  const body = new FormData();
  body.append('file', file);
  return http<MigrationBalanceComparison>('/api/MigrationChecks/compare', { method: 'POST', body });
}

export async function downloadMigrationTemplate() {
  const response = await fetch('/api/MigrationChecks/template', { credentials: 'include' });
  if (!response.ok) throw new Error('Şablon indirilemedi.');
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url;
  link.download = 'bakiye-kontrol-sablonu.xlsx';
  link.click();
  URL.revokeObjectURL(url);
}
