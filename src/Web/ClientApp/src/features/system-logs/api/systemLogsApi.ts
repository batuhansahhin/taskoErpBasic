import { http } from '../../../shared/api/httpClient';

export type SystemLogLevel = 'Error' | 'Warning';

export type SystemLogItem = {
  id: number;
  level: SystemLogLevel;
  message: string;
  exception: string | null;
  createdAt: string;
  userId: string | null;
  userName: string | null;
  requestPath: string | null;
  statusCode: number | null;
  source: string | null;
};

export type SystemLogPage = {
  items: SystemLogItem[];
  totalCount: number;
  page: number;
  pageSize: number;
  sources: string[];
  statusCodes: number[];
};

export type SystemLogFilters = {
  level: SystemLogLevel;
  search?: string;
  statusCode?: string;
  source?: string;
  dateFrom?: string;
  dateTo?: string;
  page: number;
  pageSize: number;
};

export type AuditOperation = {
  correlationId: string;
  createdAt: string;
  actorId: string | null;
  actorName: string;
  action: string;
  modules: string[];
  summary: string;
  entryCount: number;
  ipAddress: string | null;
  requestPath: string | null;
};

export type AuditOperationPage = {
  items: AuditOperation[];
  totalCount: number;
  page: number;
  pageSize: number;
};

export type AuditFilters = {
  search?: string;
  module?: string;
  action?: string;
  dateFrom?: string;
  dateTo?: string;
  page: number;
  pageSize: number;
};

export type AuditChange = {
  field: string;
  label: string;
  old: string | null;
  new: string | null;
  masked: boolean;
};

export type AuditEntry = {
  id: number;
  createdAt: string;
  action: string;
  module: string;
  entityType: string;
  entityId: string | null;
  entityLabel: string | null;
  changes: AuditChange[];
};

export type AuditOperationDetail = {
  operation: AuditOperation;
  entries: AuditEntry[];
  truncated: boolean;
};

function query(values: Record<string, string | number | undefined>) {
  const params = new URLSearchParams();
  Object.entries(values).forEach(([key, value]) => {
    if (value !== undefined && value !== '') params.set(key, String(value));
  });
  return params.toString();
}

export function getSystemLogs(filters: SystemLogFilters) {
  return http<SystemLogPage>(`/api/system-logs?${query(filters)}`);
}

export function listAuditOperations(filters: AuditFilters) {
  return http<AuditOperationPage>(`/api/system-logs/audit?${query(filters)}`);
}

export function getAuditOperation(correlationId: string) {
  return http<AuditOperationDetail>(`/api/system-logs/audit/${encodeURIComponent(correlationId)}`);
}
