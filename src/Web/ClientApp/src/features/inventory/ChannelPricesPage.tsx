import { type FormEvent, useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CFormSwitch,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { BadgePercent, Info, Package } from 'lucide-react';
import {
  type NetProfitField,
  type NetProfitResult,
  blankChannels,
  calculateNetProfit,
  marketplaceDefaults,
  numberOrZero,
  roundUpToNinety,
  suggestSalePrice,
} from '../../netProfit';
import { ErpPageHeader } from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import { EntityLookupModal, productLookupColumns } from '../../shared/components/EntityLookupModal';
import { type StockCardListItem, getChannelPrices, listStockCards, saveChannelPrices } from './api/inventoryApi';

const channelLabels: Record<string, string> = {
  Store: 'B2C / Vitrin',
  Trendyol: 'Trendyol',
  Hepsiburada: 'Hepsiburada',
  Ciceksepeti: 'Çiçeksepeti',
};

const primaryFields: [NetProfitField, string, string][] = [
  ['salePrice', 'Satış Fiyatı', 'satış fiyatı'],
  ['commissionRate', 'Komisyon %', 'komisyon'],
  ['outgoingShippingCost', 'Kargo', 'gidiş kargo'],
  ['packagingCost', 'Paketleme', 'paketleme'],
];

const advancedFields: [NetProfitField, string, string][] = [
  ['returnShippingCost', 'İade Kargo', 'iade kargo'],
  ['extraLogisticsFee', 'Ek Lojistik', 'ek lojistik'],
  ['platformServiceFee', 'Platform Hizmet', 'platform hizmet'],
  ['withholdingTaxRate', 'Stopaj %', 'stopaj'],
  ['adCostRate', 'Reklam %', 'reklam'],
  ['estimatedReturnRate', 'İade %', 'iade'],
  ['damageLossRate', 'Kırılma %', 'kırılma'],
];

const calculatedRows: [keyof NetProfitResult, string][] = [
  ['commission', 'Komisyon'],
  ['serviceVat', 'Hizmet KDV'],
  ['withholding', 'Stopaj'],
  ['adCost', 'Reklam'],
  ['returnRisk', 'İade Lojistiği'],
  ['returnCostCredit', 'İade Maliyeti Geri'],
  ['damageCost', 'Kırılma'],
  ['netVat', 'Net KDV'],
];

type ChannelRow = { [K in NetProfitField]: number | string } & {
  channel: string;
  isActive: boolean;
};

function money(value: number | string) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function FieldRows({
  fields,
  channels,
  update,
}: {
  fields: [NetProfitField, string, string][];
  channels: ChannelRow[];
  update: (channel: string, field: NetProfitField, value: string) => void;
}) {
  return (
    <>
      {fields.map(([field, label, aria]) => (
        <CTableRow key={field}>
          <CTableDataCell className="fw-semibold">{label}</CTableDataCell>
          {channels.map(row => (
            <CTableDataCell key={row.channel}>
              <CFormInput
                size="sm"
                aria-label={`${channelLabels[row.channel] ?? row.channel} ${aria}`}
                type="number"
                min="0"
                max={field.endsWith('Rate') ? '100' : undefined}
                step="0.01"
                value={String(row[field] ?? 0)}
                onChange={event => update(row.channel, field, event.target.value)}
              />
            </CTableDataCell>
          ))}
        </CTableRow>
      ))}
    </>
  );
}

export function ChannelPricesPage({ fixedStockCardId = '' }: { fixedStockCardId?: string }) {
  const embedded = Boolean(fixedStockCardId);
  const [stockCardId, setStockCardId] = useState(fixedStockCardId ? String(fixedStockCardId) : '');
  const [cardName, setCardName] = useState('');
  const [unitCost, setUnitCost] = useState('0');
  const [channels, setChannels] = useState<ChannelRow[]>(() => blankChannels());
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const [pickerOpen, setPickerOpen] = useState(false);
  const [pickerRows, setPickerRows] = useState<StockCardListItem[]>([]);
  const [selected, setSelected] = useState<StockCardListItem | null>(null);
  const [targetMargin, setTargetMargin] = useState('');
  const [targetProfit, setTargetProfit] = useState('');
  const [roundNinety, setRoundNinety] = useState(false);

  useEffect(() => {
    if (embedded) setStockCardId(String(fixedStockCardId));
  }, [embedded, fixedStockCardId]);

  useEffect(() => {
    if (!pickerOpen) return undefined;
    listStockCards()
      .then(rows => setPickerRows(rows ?? []))
      .catch(reason => setError(errorText(reason)));
    return undefined;
  }, [pickerOpen]);

  useEffect(() => {
    if (!stockCardId) return undefined;

    let cancelled = false;
    getChannelPrices(Number(stockCardId))
      .then(page => {
        if (cancelled) return;
        setCardName(page.name);
        setUnitCost(String(page.unitCost));
        setChannels(page.channels);
        setError('');
      })
      .catch(reason => {
        if (!cancelled) setError(errorText(reason));
      });

    return () => {
      cancelled = true;
    };
  }, [stockCardId]);

  const update = (channel: string, field: NetProfitField, value: string) => {
    setMessage('');
    setChannels(current => current.map(row => (row.channel === channel ? { ...row, [field]: value } : row)));
  };

  const applyDefaults = () => {
    setMessage('');
    setChannels(current =>
      current.map(row => (row.channel === 'Store' ? row : { ...row, ...marketplaceDefaults })),
    );
  };

  const applyTargets = () => {
    const marginText = targetMargin.trim();
    const profitText = targetProfit.trim();
    if (marginText === '' && profitText === '') {
      setError('Hedef net marj veya hedef net kâr girin.');
      setMessage('');
      return;
    }

    const margin = marginText === '' ? null : numberOrZero(marginText);
    const profit = profitText === '' ? null : numberOrZero(profitText);
    const missed: string[] = [];
    setChannels(current =>
      current.map(row => {
        const price = suggestSalePrice(row, unitCost, profit, margin);
        if (price === null) {
          missed.push(channelLabels[row.channel] ?? row.channel);
          return row;
        }
        return { ...row, salePrice: roundNinety ? roundUpToNinety(price) : price };
      }),
    );
    setError(missed.length ? `Bu kesintilerle hedefe ulaşılamıyor: ${missed.join(', ')}.` : '');
    setMessage(missed.length ? '' : 'Önerilen satış fiyatları kanal sütunlarına yazıldı.');
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!stockCardId) return;
    setSaving(true);
    setError('');
    setMessage('');
    try {
      await saveChannelPrices(Number(stockCardId), {
        channels: channels.map(row => ({
          channel: row.channel,
          salePrice: numberOrZero(row.salePrice),
          vatRate: numberOrZero(row.vatRate),
          commissionRate: numberOrZero(row.commissionRate),
          outgoingShippingCost: numberOrZero(row.outgoingShippingCost),
          returnShippingCost: numberOrZero(row.returnShippingCost),
          extraLogisticsFee: numberOrZero(row.extraLogisticsFee),
          packagingCost: numberOrZero(row.packagingCost),
          platformServiceFee: numberOrZero(row.platformServiceFee),
          withholdingTaxRate: numberOrZero(row.withholdingTaxRate),
          adCostRate: numberOrZero(row.adCostRate),
          estimatedReturnRate: numberOrZero(row.estimatedReturnRate),
          damageLossRate: numberOrZero(row.damageLossRate),
          isActive: row.isActive !== false,
        })),
      });
      setMessage(`${cardName} kanal fiyatları kaydedildi.`);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const bodyContent = (
    <form onSubmit={save} className="d-flex flex-column gap-3 tasko-calm-form p-0">
      {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0 py-2 small">{message}</CAlert>}

      {!embedded && (
        <div className="d-flex align-items-center gap-3 flex-wrap">
          <CButton id="channel-pick" type="button" color="primary" onClick={() => setPickerOpen(true)}>
            <Package size={16} style={{ color: 'var(--tasko-gold)' }} aria-hidden="true" />
            <span>Stoktan Ürün Seç</span>
          </CButton>
          <span id="channel-summary" className="tasko-gold-pill">
            <Info size={14} aria-hidden="true" />
            <span>
              {stockCardId
                ? `${cardName || selected?.name || ''} · Birim maliyet ${money(unitCost)} TL`
                : 'Ürün seçilmedi. Alış maliyetini yazarak dört kanalı simüle edebilirsiniz.'}
            </span>
          </span>
        </div>
      )}

      <div className="tasko-calc-panel">
        <div className="tasko-form-section-title mb-3">Satış Kanalları &amp; Hızlı Fiyat Hesaplama</div>
        <CRow className="g-3 align-items-end">
          <CCol md={3}>
            <CFormLabel htmlFor="channel-cost">Alış Maliyeti (TL)</CFormLabel>
            <CFormInput size="sm" id="channel-cost" type="number" min="0" step="0.01" value={unitCost} onChange={event => setUnitCost(event.target.value)} />
          </CCol>
          <CCol md={3}>
            <CFormLabel htmlFor="target-margin">Hedef Net Marj (%)</CFormLabel>
            <CFormInput size="sm" id="target-margin" type="number" step="0.01" placeholder="Örn. 25" value={targetMargin} onChange={event => setTargetMargin(event.target.value)} />
          </CCol>
          <CCol md={3}>
            <CFormLabel htmlFor="target-profit">Hedef Net Kâr (TL)</CFormLabel>
            <CFormInput size="sm" id="target-profit" type="number" step="0.01" placeholder="Örn. 50,00" value={targetProfit} onChange={event => setTargetProfit(event.target.value)} />
          </CCol>
          <CCol md={3} className="pb-2">
            <CFormSwitch
              id="round-ninety"
              label=".90'a Yuvarla"
              checked={roundNinety}
              onChange={event => setRoundNinety(event.target.checked)}
            />
          </CCol>
          <CCol xs={12} className="d-flex flex-wrap gap-2 pt-1">
            <CButton id="apply-target-prices" type="button" color="primary" onClick={applyTargets}>
              Fiyatları Hesapla ve Uygula
            </CButton>
            <CButton id="apply-market-defaults" type="button" color="light" className="tasko-btn-outline" onClick={applyDefaults}>
              Pazaryeri Varsayılanlarını Uygula
            </CButton>
          </CCol>
        </CRow>
      </div>

      <div className="tasko-channel-cards">
        {channels.map(row => {
          const profit = calculateNetProfit(row, unitCost);
          const quoted = numberOrZero(row.salePrice) > 0 ? profit : { netProfit: 0, marginPercent: 0 };
          const breakEven = suggestSalePrice(row, unitCost, 0, null);
          const marginClass = quoted.marginPercent > 0 ? 'is-positive' : quoted.marginPercent < 0 ? 'is-negative' : '';
          return (
            <div id={`profit-card-${row.channel}`} className="tasko-channel-card" key={row.channel}>
              <div className="ch-head">
                <span>{channelLabels[row.channel] ?? row.channel}</span>
                <span className={`tasko-brand-dot brand-${row.channel}`} aria-hidden="true" />
              </div>
              <div className="ch-price">{money(row.salePrice as number)} TL</div>
              <hr className="ch-divider" />
              <div className="ch-stats">
                <div>
                  <span>Cebe Kalan</span>
                  <strong>{money(quoted.netProfit)} TL</strong>
                </div>
                <div>
                  <span>Net Marj</span>
                  <strong className={marginClass}>%{money(quoted.marginPercent)}</strong>
                </div>
                <div>
                  <span>Başabaş</span>
                  <strong>{breakEven === null ? '—' : `${money(breakEven)} TL`}</strong>
                </div>
              </div>
            </div>
          );
        })}
      </div>

      <div className="border rounded overflow-hidden">
        <CTable hover responsive className="tasko-cui-table mb-0" id="channel-table">
          <CTableHead>
            <CTableRow>
              <CTableHeaderCell style={{ width: '20%' }}>Kalem</CTableHeaderCell>
              {channels.map(row => (
                <CTableHeaderCell id={`channel-col-${row.channel}`} key={row.channel} style={{ width: '20%' }}>
                  {channelLabels[row.channel] ?? row.channel}
                </CTableHeaderCell>
              ))}
            </CTableRow>
          </CTableHead>
          <CTableBody>
            <FieldRows fields={primaryFields} channels={channels} update={update} />
            <CTableRow>
              <CTableDataCell className="fw-semibold">KDV</CTableDataCell>
              {channels.map(row => (
                <CTableDataCell key={row.channel}>
                  <CFormSelect
                    size="sm"
                    aria-label={`${channelLabels[row.channel] ?? row.channel} KDV`}
                    value={String(Number(row.vatRate))}
                    onChange={event => update(row.channel, 'vatRate', event.target.value)}
                  >
                    <option value="1">%1</option>
                    <option value="10">%10</option>
                    <option value="20">%20</option>
                  </CFormSelect>
                </CTableDataCell>
              ))}
            </CTableRow>
          </CTableBody>
        </CTable>
      </div>

      <details id="channel-advanced" className="border rounded p-3">
        <summary className="small fw-semibold" style={{ cursor: 'pointer' }}>
          Gelişmiş Kesinti ve Vergi Detayları
        </summary>
        <div className="mt-3">
          <CTable hover responsive className="tasko-cui-table mb-0">
            <CTableHead>
              <CTableRow>
                <CTableHeaderCell>Kalem</CTableHeaderCell>
                {channels.map(row => (
                  <CTableHeaderCell key={row.channel}>{channelLabels[row.channel] ?? row.channel}</CTableHeaderCell>
                ))}
              </CTableRow>
            </CTableHead>
            <CTableBody>
              <FieldRows fields={advancedFields} channels={channels} update={update} />
              {calculatedRows.map(([key, label]) => (
                <CTableRow key={key}>
                  <CTableDataCell className="fw-semibold">{label}</CTableDataCell>
                  {channels.map(row => (
                    <CTableDataCell key={row.channel} className="font-monospace small">
                      {money(calculateNetProfit(row, unitCost)[key])} TL
                    </CTableDataCell>
                  ))}
                </CTableRow>
              ))}
            </CTableBody>
          </CTable>
        </div>
      </details>

      <div className="d-flex justify-content-end pt-1">
        <CButton id="channel-save" type="submit" color="primary" disabled={!stockCardId || saving}>
          Kanal Fiyatlarını Kaydet
        </CButton>
      </div>

      {pickerOpen && (
        <EntityLookupModal
          title="Stok Kartı Seçiniz"
          dialogId="channel-picker"
          titleId="channel-picker-title"
          searchId="channel-search"
          rows={pickerRows}
          columns={productLookupColumns}
          rowKey={row => row.id}
          searchText={row => [row.code, row.name, row.barcode].filter(Boolean).join(' ')}
          onClose={() => setPickerOpen(false)}
          onConfirm={row => {
            setSelected(row);
            setStockCardId(String(row.id));
            setPickerOpen(false);
          }}
        />
      )}
    </form>
  );

  if (embedded) {
    return bodyContent;
  }

  return (
    <div className="d-flex flex-column gap-3" style={{ maxWidth: '1200px' }}>
      <ErpPageHeader
        icon={<BadgePercent size={20} strokeWidth={2.1} />}
        title="Fiyatlar ve Kâr"
        subtitle="B2C Vitrin ve pazaryerleri için hedef marj simülasyonu ve fiyat matrisi"
      />
      <CCard className="tasko-cui-card">
        <CCardBody className="p-4">{bodyContent}</CCardBody>
        <CCardFooter className="d-none" />
      </CCard>
    </div>
  );
}
