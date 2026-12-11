import { ErpTabbedPage } from '../../shared/components/coreui';
import { B2CCouponsPage } from '../b2c-admin/B2CAdminPages';
import { CampaignsPage } from './CampaignsPage';

/** Kampanya & Kuponlar: kampanyalar ve vitrin kuponları tek menü öğesinde sekmeli. */
export function CampaignsCouponsPage() {
  return (
    <ErpTabbedPage
      label="Kampanya ve kupon sekmeleri"
      tabs={[
        { id: 'kampanyalar', title: 'Kampanyalar', content: <CampaignsPage /> },
        { id: 'kuponlar', title: 'Kuponlar', content: <B2CCouponsPage /> },
      ]}
    />
  );
}
