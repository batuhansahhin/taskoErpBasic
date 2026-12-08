import '@coreui/coreui/dist/css/coreui.min.css';
import './styles.scss';
import './theme/coreui-theme.scss';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import App from './App';

const baseUrl = document.getElementsByTagName('base')[0]?.getAttribute('href') ?? undefined;
const container = document.getElementById('root');
if (!container) throw new Error('Kök eleman bulunamadı.');

createRoot(container).render(
  <BrowserRouter basename={baseUrl}>
    <App />
  </BrowserRouter>
);
