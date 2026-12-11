import { ErpTabbedPage } from '../../shared/components/coreui';
import { SetupPage } from '../setup/SetupPage';
import { CompanyInfoPage } from './CompanyInfoPage';

/** Şirket Bilgileri & Kurulum: mevcut iki ekran tek menü öğesinde sekmeli (yalnız Yönetici). */
export function CompanySetupPage() {
  return (
    <ErpTabbedPage
      label="Şirket ve kurulum sekmeleri"
      tabs={[
        { id: 'sirket', title: 'Şirket Bilgileri', content: <CompanyInfoPage /> },
        { id: 'kurulum', title: 'Kurulum', content: <SetupPage /> },
      ]}
    />
  );
}
