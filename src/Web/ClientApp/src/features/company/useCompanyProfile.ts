import { useCallback, useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import { type CompanyProfile, type CompanySeries, getCompanyProfile, saveCompanyProfile } from './api/companyApi';

export type CompanyProfileChanges = Partial<Pick<CompanyProfile, 'name' | 'taxNumber' | 'quantityPrecision' | 'pricePrecision' | 'pricesExcludeVat'>> & {
  series?: Pick<CompanySeries, 'key' | 'prefix' | 'digits'>[];
};

/**
 * Firma sayfaları tek PUT ucunu paylaşır. Her sayfa yalnız kendi alanlarını değiştirir;
 * diğer alanlar son yüklenen değerle gider. Kalıp listesi boş giderse kalıplara dokunulmaz.
 */
export function useCompanyProfile() {
  const [profile, setProfile] = useState<CompanyProfile | null>(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const apply = useCallback((next: CompanyProfile) => {
    setProfile(next);
    window.dispatchEvent(new CustomEvent('tasko-company', { detail: next.name }));
  }, []);

  useEffect(() => {
    getCompanyProfile().then(apply).catch(reason => setError(errorText(reason)));
  }, [apply]);

  const save = async (changes: CompanyProfileChanges, successText: string) => {
    if (!profile) return false;
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const saved = await saveCompanyProfile({
        name: changes.name ?? profile.name,
        taxNumber: changes.taxNumber !== undefined ? changes.taxNumber : profile.taxNumber ?? null,
        quantityPrecision: changes.quantityPrecision ?? profile.quantityPrecision,
        pricePrecision: changes.pricePrecision ?? profile.pricePrecision,
        pricesExcludeVat: changes.pricesExcludeVat ?? profile.pricesExcludeVat,
        series: changes.series ?? [],
      });
      apply(saved);
      setMessage(successText);
      return true;
    } catch (reason) {
      setError(errorText(reason));
      return false;
    } finally {
      setSaving(false);
    }
  };

  return { profile, error, message, saving, save };
}
