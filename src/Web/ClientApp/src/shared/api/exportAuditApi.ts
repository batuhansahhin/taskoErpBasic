import { http } from './httpClient';

export type ExportRecord = {
  screen: string;
  label: string;
  rowCount: number;
  scope?: string;
  filters?: string;
};

/** Tarayıcıda üretilen dışa aktarımı işlem geçmişine yazar; kayıt hatası dışa aktarımı engellemez. */
export function recordExport(record: ExportRecord) {
  return http<null>('/api/exports', { method: 'POST', body: JSON.stringify(record) }).catch(() => null);
}
