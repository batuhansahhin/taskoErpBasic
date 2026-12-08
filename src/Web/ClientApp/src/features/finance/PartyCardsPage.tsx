import { type FormEvent, type MouseEvent, useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import type { CustomerLedgerEntryType, PartyKind, PaymentMethod, SupplierLedgerEntryType } from '../../shared/api/enums';
import {
  type LedgerItem,
  type PartyListItem,
  type PartyResource,
  type SupplierDetail,
  collectFromCustomer,
  deleteCustomer,
  deleteSupplier,
  getCustomer,
  getPartyForm,
  getSupplier,
  listParties,
  paySupplier,
  recordOpeningBalance,
  recordSupplierOpeningBalance,
  saveCustomerDealer,
  saveParty,
  updateCustomer,
  updateSupplier,
} from './api/financeApi';

type PartyDetail = Omit<SupplierDetail, 'entries'> & {
  entries: LedgerItem<CustomerLedgerEntryType | SupplierLedgerEntryType>[];
  phone?: string | null;
  creditLimit?: number;
  note?: string | null;
  isB2BDealer?: boolean;
  dealerLoginCode?: string | null;
  hasDealerPassword?: boolean;
};

function money(value?: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

const entryLabels: Record<CustomerLedgerEntryType | SupplierLedgerEntryType, string> = {
  CreditSale: 'Veresiye satış',
  Collection: 'Tahsilat',
  ReturnCredit: 'İade',
  OpeningBalance: 'Devir borç',
  PurchasePayable: 'Alım borcu',
  Payment: 'Ödeme',
};

const methodLabels: Partial<Record<PaymentMethod, string>> = {
  Cash: 'Nakit',
  Card: 'Kart',
};

export function PartyCardsPage({ title, resource }: { title: string; resource: PartyResource }) {
  const isCustomer = resource === 'Customers';
  const [rows, setRows] = useState<PartyListItem[]>([]);
  const [creating, setCreating] = useState(false);
  const [nextCode, setNextCode] = useState('');
  const [name, setName] = useState('');
  const [partyKind, setPartyKind] = useState<PartyKind>('Company');
  const [invoiceCity, setInvoiceCity] = useState('');
  const [invoiceDistrict, setInvoiceDistrict] = useState('');
  const [invoiceAddress, setInvoiceAddress] = useState('');
  const [phone, setPhone] = useState('');
  const [creditLimit, setCreditLimit] = useState('0');
  const [note, setNote] = useState('');
  const [isDealer, setIsDealer] = useState(false);
  const [dealerCode, setDealerCode] = useState('');
  const [dealerPassword, setDealerPassword] = useState('');
  const [detail, setDetail] = useState<PartyDetail | null>(null);
  const [dealerDraft, setDealerDraft] = useState({ enabled: false, code: '', password: '' });
  const [collecting, setCollecting] = useState<PartyListItem | null>(null);
  const [collectAmount, setCollectAmount] = useState('');
  const [collectMethod, setCollectMethod] = useState<PaymentMethod>('Cash');
  const [collectNote, setCollectNote] = useState('');
  const [openingAmount, setOpeningAmount] = useState('');
  const [openingNote, setOpeningNote] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const list = await listParties(resource);
    setRows(list);
    return list;
  };

  const patchDetail = (patch: Partial<PartyDetail>) => {
    setDetail(current => (current ? { ...current, ...patch } : current));
  };

  const loadDetail = async (id: number) => {
    if (isCustomer) {
      const card = await getCustomer(id);
      setDetail(card);
      setDealerDraft({ enabled: Boolean(card.isB2BDealer), code: card.dealerLoginCode || '', password: '' });
      return card;
    }
    const card = await getSupplier(id);
    setDetail(card);
    return card;
  };

  useEffect(() => {
    setCreating(false);
    setDetail(null);
    setCollecting(null);
    load().catch(reason => setError(errorText(reason)));
  }, [resource]);

  const openNew = async () => {
    setError('');
    setMessage('');
    setName('');
    setPartyKind('Company');
    setInvoiceCity('');
    setInvoiceDistrict('');
    setInvoiceAddress('');
    setPhone('');
    setCreditLimit('0');
    setNote('');
    setIsDealer(false);
    setDealerCode('');
    setDealerPassword('');
    try {
      const form = await getPartyForm(resource);
      setNextCode(form.nextCode);
      setCreating(true);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const save = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    const identity = { partyKind, invoiceCity, invoiceDistrict, invoiceAddress };
    const body = isCustomer
      ? {
          name,
          phone,
          creditLimit: Number(creditLimit || 0),
          note,
          isB2BDealer: isDealer,
          dealerLoginCode: dealerCode,
          dealerPassword,
          ...identity,
        }
      : { name, ...identity };
    try {
      await saveParty(resource, body);
      setCreating(false);
      setMessage('Kart kaydedildi.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const openDetail = async (row: PartyListItem) => {
    setError('');
    try {
      await loadDetail(row.id);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const openCollect = (row: PartyListItem, event: MouseEvent<HTMLButtonElement>) => {
    event.stopPropagation();
    setError('');
    setMessage('');
    setCollectAmount('');
    setCollectMethod('Cash');
    setCollectNote('');
    setCollecting(row);
  };

  const collect = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!collecting) return;
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const result = isCustomer
        ? await collectFromCustomer(collecting.id, {
            amount: Number(collectAmount),
            paymentMethod: collectMethod,
            note: collectNote,
          })
        : await paySupplier(collecting.id, {
            amount: Number(collectAmount),
            paymentMethod: collectMethod,
            note: collectNote,
          });
      setCollecting(null);
      setMessage(`${isCustomer ? 'Tahsilat' : 'Ödeme'} kaydedildi. Güncel borç ${money(result.balance)} TL.`);
      await load();
      if (detail?.id === collecting.id) await loadDetail(collecting.id);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const saveDealer = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!detail) return;
    setSaving(true);
    setError('');
    setMessage('');
    try {
      await saveCustomerDealer(detail.id, {
        isB2BDealer: dealerDraft.enabled,
        dealerLoginCode: dealerDraft.code,
        dealerPassword: dealerDraft.password,
      });
      setMessage('Bayi girişi kaydedildi.');
      await loadDetail(detail.id);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const addOpening = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!detail) return;
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const result = isCustomer
        ? await recordOpeningBalance(detail.id, { amount: Number(openingAmount), note: openingNote })
        : await recordSupplierOpeningBalance(detail.id, { amount: Number(openingAmount), note: openingNote });
      setOpeningAmount('');
      setOpeningNote('');
      setMessage(`Devir borç eklendi. Güncel borç ${money(result.balance)} TL.`);
      await load();
      await loadDetail(detail.id);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const saveCard = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!detail) return;
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const identity = {
        partyKind: detail.partyKind || 'Company',
        invoiceCity: detail.invoiceCity || '',
        invoiceDistrict: detail.invoiceDistrict || '',
        invoiceAddress: detail.invoiceAddress || '',
        isActive: detail.isActive !== false,
      };
      if (isCustomer) {
        await updateCustomer(detail.id, {
          code: detail.code,
          name: detail.name,
          phone: detail.phone,
          creditLimit: Number(detail.creditLimit || 0),
          note: detail.note,
          ...identity,
        });
        await loadDetail(detail.id);
      } else {
        await updateSupplier(detail.id, {
          code: detail.code,
          name: detail.name,
          ...identity,
        });
        setDetail(await getSupplier(detail.id));
      }
      setMessage(detail.isActive === false ? 'Kart pasife alındı.' : 'Kart kaydedildi.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const removeCard = async () => {
    if (!detail || detail.codeLocked) return;
    setSaving(true);
    setError('');
    try {
      if (isCustomer) await deleteCustomer(detail.id);
      else await deleteSupplier(detail.id);
      setDetail(null);
      setMessage('Kart silindi.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const columns = isCustomer ? 5 : 4;

  return (
    <div>
      <header style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
        <h2 id="party-card-title">{title}</h2>
        <button id="party-card-new" type="button" onClick={openNew}>Yeni</button>
      </header>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}

      {creating && (
        <form id="party-card-form" onSubmit={save}>
          <label>
            Kod
            <input id="party-card-code" value={nextCode} readOnly />
          </label>
          <label>
            Ad
            <input id="party-card-name" value={name} maxLength={200} onChange={event => setName(event.target.value)} required />
          </label>
          <label>
            Kişi veya şirket
            <select id="party-card-kind" value={partyKind} onChange={event => setPartyKind(event.target.value === 'Person' ? 'Person' : 'Company')}>
              <option value="Person">Kişi</option>
              <option value="Company">Şirket</option>
            </select>
          </label>
          <label>
            İl
            <input id="party-card-city" value={invoiceCity} maxLength={80} onChange={event => setInvoiceCity(event.target.value)} />
          </label>
          <label>
            İlçe
            <input id="party-card-district" value={invoiceDistrict} maxLength={80} onChange={event => setInvoiceDistrict(event.target.value)} />
          </label>
          <label>
            Fatura adresi
            <input id="party-card-address" value={invoiceAddress} maxLength={500} onChange={event => setInvoiceAddress(event.target.value)} />
          </label>
          {isCustomer && (
            <>
              <label>
                Telefon
                <input id="customer-phone" value={phone} maxLength={32} onChange={event => setPhone(event.target.value)} />
              </label>
              <label>
                Kredi limiti (TL)
                <input id="customer-credit-limit" type="number" min="0" step="0.01" value={creditLimit} onChange={event => setCreditLimit(event.target.value)} />
              </label>
              <label>
                Not
                <input id="customer-note" value={note} maxLength={500} onChange={event => setNote(event.target.value)} />
              </label>
              <p>Limit 0 ise veresiye sınırı uygulanmaz. Bayi açık hesabı limiti aşamaz.</p>
              <label className="channel-check">
                <input id="customer-dealer" type="checkbox" checked={isDealer} onChange={event => setIsDealer(event.target.checked)} />
                B2B bayi yetkisi
              </label>
              {isDealer && (
                <>
                  <label>
                    Bayi giriş kodu
                    <input id="customer-dealer-code" value={dealerCode} maxLength={50} onChange={event => setDealerCode(event.target.value)} required />
                  </label>
                  <label>
                    Bayi şifresi
                    <input id="customer-dealer-password" type="password" value={dealerPassword} minLength={6} onChange={event => setDealerPassword(event.target.value)} required />
                  </label>
                </>
              )}
            </>
          )}
          <button id="party-card-save" type="submit" disabled={saving}>Kaydet</button>
          <button type="button" className="secondary" onClick={() => setCreating(false)}>Vazgeç</button>
        </form>
      )}

      <div className="table-scroll">
        <table id="party-card-list">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Ad</th>
              {isCustomer && <th>Telefon</th>}
              <th>Güncel borç</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && (
              <tr>
                <td colSpan={columns}>Kayıt yok.</td>
              </tr>
            )}
            {rows.map(row => (
              <tr key={row.id} onClick={() => openDetail(row)}>
                <td>{row.code}</td>
                <td>{row.name}</td>
                {isCustomer && <td>{row.phone || '—'}</td>}
                <td>{money(row.balance)} TL</td>
                <td>
                  <button id={`${isCustomer ? 'customer-collect' : 'supplier-pay'}-${row.id}`} type="button" className="secondary" onClick={event => openCollect(row, event)}>
                    {isCustomer ? 'Borçtan Düş' : 'Öde'}
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {detail && (
        <>
          <button type="button" className="drawer-backdrop" aria-label="Kapat" onClick={() => setDetail(null)} />
          <aside className="drawer" id={isCustomer ? 'customer-detail' : 'supplier-detail'}>
            <header className="drawer-head">
              <h2>{detail.code} — {detail.name}</h2>
              <button type="button" className="secondary" onClick={() => setDetail(null)}>Kapat</button>
            </header>
            <form id="customer-card-form" onSubmit={saveCard}>
              <label>
                Kod
                <input id="customer-code" value={detail.code} readOnly={detail.codeLocked} onChange={event => patchDetail({ code: event.target.value })} />
              </label>
              {detail.codeLocked && <p>Hareket görmüş kartın kodu kilitli. Kart yalnız pasife alınabilir.</p>}
              <label>
                Ad
                <input id="party-detail-name" value={detail.name} maxLength={200} onChange={event => patchDetail({ name: event.target.value })} required />
              </label>
              <label>
                Kişi veya şirket
                <select id="party-detail-kind" value={detail.partyKind || 'Company'} onChange={event => patchDetail({ partyKind: event.target.value === 'Person' ? 'Person' : 'Company' })}>
                  <option value="Person">Kişi</option>
                  <option value="Company">Şirket</option>
                </select>
              </label>
              <label>
                İl
                <input id="party-detail-city" value={detail.invoiceCity || ''} maxLength={80} onChange={event => patchDetail({ invoiceCity: event.target.value })} />
              </label>
              <label>
                İlçe
                <input id="party-detail-district" value={detail.invoiceDistrict || ''} maxLength={80} onChange={event => patchDetail({ invoiceDistrict: event.target.value })} />
              </label>
              <label>
                Fatura adresi
                <input id="party-detail-address" value={detail.invoiceAddress || ''} maxLength={500} onChange={event => patchDetail({ invoiceAddress: event.target.value })} />
              </label>
              <label className="channel-check">
                <input id="customer-active" type="checkbox" checked={detail.isActive !== false} onChange={event => patchDetail({ isActive: event.target.checked })} />
                Aktif
              </label>
              <button id="customer-card-save" type="submit" disabled={saving}>Kartı kaydet</button>
              <button id="customer-delete" type="button" className="secondary" disabled={detail.codeLocked || saving} onClick={removeCard}>Sil</button>
            </form>
            <p>
              {isCustomer ? (detail.phone || 'Telefon yok') : 'Tedarikçi'}
              {' · '}Güncel borç {money(detail.balance)} TL
              {isCustomer && Number(detail.creditLimit) > 0 ? ` · Limit ${money(detail.creditLimit)} TL` : ''}
            </p>
            {isCustomer && detail.note && <p>{detail.note}</p>}
            <div className="table-scroll">
              <table id={isCustomer ? 'customer-statement' : 'supplier-statement'}>
                <thead>
                  <tr>
                    <th>Tarih</th>
                    <th>İşlem</th>
                    <th>Belge</th>
                    <th>Tutar</th>
                    <th>Ödeme</th>
                    <th>Not</th>
                  </tr>
                </thead>
                <tbody>
                  {(detail.entries ?? []).length === 0 && (
                    <tr>
                      <td colSpan={6}>Ekstre boş.</td>
                    </tr>
                  )}
                  {(detail.entries ?? []).map(entry => (
                    <tr key={entry.id}>
                      <td>{entry.transactionDate}</td>
                      <td>{entryLabels[entry.entryType] ?? entry.entryType}</td>
                      <td>{entry.documentNo || '—'}</td>
                      <td>{money(entry.amount)} TL</td>
                      <td>{(entry.paymentMethod && methodLabels[entry.paymentMethod]) || '—'}</td>
                      <td>{entry.note || '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {isCustomer && <form id="customer-dealer-form" onSubmit={saveDealer}>
              <h3>B2B bayi girişi</h3>
              <label className="channel-check">
                <input id="customer-detail-dealer" type="checkbox" checked={dealerDraft.enabled} onChange={event => setDealerDraft(current => ({ ...current, enabled: event.target.checked }))} />
                Bayi yetkisi ver
              </label>
              {dealerDraft.enabled && (
                <>
                  <label>
                    Giriş kodu
                    <input id="customer-detail-dealer-code" value={dealerDraft.code} maxLength={50} onChange={event => setDealerDraft(current => ({ ...current, code: event.target.value }))} required />
                  </label>
                  <label>
                    Şifre
                    <input id="customer-detail-dealer-password" type="password" value={dealerDraft.password} placeholder={detail.hasDealerPassword ? 'Kayıtlı, değiştirmek için yazın' : 'En az 6 karakter'} onChange={event => setDealerDraft(current => ({ ...current, password: event.target.value }))} />
                  </label>
                </>
              )}
              <button id="customer-dealer-save" type="submit" disabled={saving}>Bayi girişini kaydet</button>
            </form>}
            <form id={isCustomer ? 'customer-opening-form' : 'supplier-opening-form'} onSubmit={addOpening}>
              <h3>Devir borç</h3>
              <label>
                Tutar
                <input id={isCustomer ? 'customer-opening-amount' : 'supplier-opening-amount'} type="number" min="0.01" step="0.01" value={openingAmount} onChange={event => setOpeningAmount(event.target.value)} required />
              </label>
              <label>
                Not
                <input id={isCustomer ? 'customer-opening-note' : 'supplier-opening-note'} value={openingNote} maxLength={500} onChange={event => setOpeningNote(event.target.value)} />
              </label>
              <button id={isCustomer ? 'customer-opening-save' : 'supplier-opening-save'} type="submit" disabled={saving}>Devir ekle</button>
            </form>
          </aside>
        </>
      )}

      {collecting && (
        <>
          <button type="button" className="drawer-backdrop modal-backdrop" aria-label="Kapat" onClick={() => setCollecting(null)} />
          <form className="modal-card" id={isCustomer ? 'customer-collect-form' : 'supplier-pay-form'} role="dialog" aria-labelledby="party-pay-title" onSubmit={collect}>
            <h2 id="party-pay-title">{isCustomer ? 'Borçtan düş' : 'Tedarikçi ödeme'}</h2>
            <p>{collecting.name} · Güncel borç {money(collecting.balance)} TL</p>
            <label>
              Tutar
              <input id={isCustomer ? 'customer-collect-amount' : 'supplier-pay-amount'} type="number" min="0.01" step="0.01" value={collectAmount} onChange={event => setCollectAmount(event.target.value)} required />
            </label>
            <label>
              Ödeme
              <select id={isCustomer ? 'customer-collect-method' : 'supplier-pay-method'} value={collectMethod} onChange={event => setCollectMethod(event.target.value === 'Card' ? 'Card' : 'Cash')}>
                <option value="Cash">Nakit</option>
                <option value="Card">Kart</option>
              </select>
            </label>
            <label>
              Not
              <input id={isCustomer ? 'customer-collect-note' : 'supplier-pay-note'} value={collectNote} maxLength={500} onChange={event => setCollectNote(event.target.value)} />
            </label>
            <div className="drawer-actions">
              <button id={isCustomer ? 'customer-collect-save' : 'supplier-pay-save'} type="submit" disabled={saving}>{isCustomer ? 'Düş' : 'Öde'}</button>
              <button type="button" className="secondary" onClick={() => setCollecting(null)}>Vazgeç</button>
            </div>
          </form>
        </>
      )}
    </div>
  );
}
