import { useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { money } from '../../../shared/utils/formatters';
import {
  applyStorefrontCoupon,
  checkoutStorefront,
  getStorefrontAppearance,
  getStorefrontShipping,
  type StorefrontAppearance,
  type StorefrontShipping,
  type StorefrontDeliveryMethod,
} from '../api/storefrontApi';
import { listStorefrontAddresses, readStorefrontSession, type StorefrontAddress } from '../api/storefrontAccountApi';
import { useStorefrontCart } from '../cart/StorefrontCart';
import { storefrontError } from '../StorefrontLayout';

export function CheckoutPage() {
  const cart = useStorefrontCart();
  const navigate = useNavigate();
  const session = readStorefrontSession();
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [shipping, setShipping] = useState<StorefrontShipping | null>(null);
  const [appearance, setAppearance] = useState<StorefrontAppearance | null>(null);
  const [addresses, setAddresses] = useState<StorefrontAddress[]>([]);
  const [addressId, setAddressId] = useState<number | null>(null);
  const [delivery, setDelivery] = useState<StorefrontDeliveryMethod>('Cargo');
  const [form, setForm] = useState({
    customerName: '',
    phone: '',
    city: '',
    district: '',
    address: '',
    paymentMethod: 'Kapıda Ödeme' as 'Kapıda Ödeme' | 'Havale-EFT' | 'Kredi Kartı',
    invoiceType: 'Bireysel' as 'Bireysel' | 'Kurumsal',
    taxId: '',
    companyTitle: '',
  });
  const [couponCode, setCouponCode] = useState('');
  const [discount, setDiscount] = useState(0);
  const [appliedCode, setAppliedCode] = useState('');

  useEffect(() => {
    getStorefrontShipping().then(setShipping).catch(() => setShipping(null));
    getStorefrontAppearance().then(setAppearance).catch(() => setAppearance(null));
  }, []);

  useEffect(() => {
    if (!session) return;
    listStorefrontAddresses()
      .then(rows => {
        setAddresses(rows);
        const preferred = rows.find(item => item.isDefault) ?? rows[0];
        if (preferred) {
          setAddressId(preferred.id);
          setForm(current => ({
            ...current,
            customerName: preferred.recipientName,
            phone: preferred.phone || current.phone,
            city: preferred.city,
            district: preferred.district || '',
            address: preferred.fullAddress,
          }));
        }
      })
      .catch(() => setAddresses([]));
  }, [session?.accessToken]);

  const pickup = delivery === 'StorePickup' && Boolean(shipping?.storePickupEnabled);
  const shippingFee = !pickup && shipping && shipping.freeShippingThreshold > 0 && cart.total < shipping.freeShippingThreshold
    ? shipping.shippingFee
    : 0;

  const applyCoupon = async () => {
    setError('');
    setDiscount(0);
    setAppliedCode('');
    if (!couponCode.trim()) return;
    try {
      const quote = await applyStorefrontCoupon(couponCode.trim(), cart.total);
      setDiscount(quote.discountAmount);
      setAppliedCode(quote.code);
    } catch (reason) {
      setError(storefrontError(reason));
    }
  };

  const pickAddress = (row: StorefrontAddress) => {
    setAddressId(row.id);
    setForm(current => ({
      ...current,
      customerName: row.recipientName,
      phone: row.phone || '',
      city: row.city,
      district: row.district || '',
      address: row.fullAddress,
    }));
  };

  const update = (key: 'customerName' | 'phone' | 'city' | 'district' | 'address', value: string) => {
    setAddressId(null);
    setForm(current => ({ ...current, [key]: value }));
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    try {
      const created = await checkoutStorefront({
        customerName: form.customerName,
        phone: form.phone,
        city: form.city,
        district: form.district,
        address: form.address,
        paymentMethod: form.paymentMethod,
        deliveryMethod: pickup ? 'StorePickup' : 'Cargo',
        invoiceType: form.invoiceType,
        taxId: form.invoiceType === 'Kurumsal' ? form.taxId : undefined,
        companyTitle: form.invoiceType === 'Kurumsal' ? form.companyTitle : undefined,
        couponCode: appliedCode || undefined,
        wantGiftPackage: cart.wantGiftPackage,
        giftNote: cart.wantGiftPackage ? cart.giftNote : undefined,
        addressId: addressId || undefined,
        lines: cart.lines.map(line => ({ slug: line.slug, quantity: line.quantity })),
      });
      cart.clear();
      if (created.paymentRedirectUrl) {
        window.location.assign(created.paymentRedirectUrl);
        return;
      }
      navigate(`/siparis/${encodeURIComponent(created.orderNumber || created.documentNo)}`, {
        state: {
          orderNumber: created.orderNumber,
          documentNo: created.documentNo,
          total: created.total,
          shippingFee: created.shippingFee,
          discountAmount: created.discountAmount,
          bankAccountInfo: created.bankAccountInfo,
        },
      });
    } catch (reason) {
      setError(storefrontError(reason));
    } finally {
      setSaving(false);
    }
  };

  if (cart.lines.length === 0) {
    return (
      <section>
        <h1>Ödeme</h1>
        <p>Sepetiniz boş.</p>
        <Link to="/">Vitrine dön</Link>
      </section>
    );
  }

  return (
    <section className="store-checkout">
      <h1>Siparişi tamamla</h1>
      {error && <p role="alert">{error}</p>}
      {session && addresses.length > 0 && (
        <div className="store-saved-addresses">
          <h2>Kayıtlı adresler</h2>
          <div className="store-address-picks">
            {addresses.map(row => (
              <button
                key={row.id}
                type="button"
                className={addressId === row.id ? 'is-active' : undefined}
                onClick={() => pickAddress(row)}
              >
                <strong>{row.title}</strong>
                <span>{row.recipientName}</span>
                <small>{row.fullAddress}</small>
              </button>
            ))}
          </div>
          <Link to="/hesabim/adreslerim">Adres yönet</Link>
        </div>
      )}
      <form onSubmit={submit}>
        <label>
          Müşteri adı
          <input required maxLength={200} value={form.customerName} onChange={event => update('customerName', event.target.value)} />
        </label>
        <label>
          Telefon
          <input required maxLength={32} value={form.phone} onChange={event => update('phone', event.target.value)} />
        </label>
        {shipping?.storePickupEnabled && (
          <fieldset>
            <legend>Teslimat</legend>
            <label>
              <input type="radio" name="delivery" checked={!pickup} onChange={() => setDelivery('Cargo')} />
              Kargo ile adrese teslim
            </label>
            <label>
              <input type="radio" name="delivery" checked={pickup} onChange={() => setDelivery('StorePickup')} />
              Mağazadan teslim al (kargo ücreti yok)
            </label>
            {pickup && shipping.storePickupAddress && <p>Teslim adresi: {shipping.storePickupAddress}</p>}
          </fieldset>
        )}
        <label>
          İl
          <input required={!pickup} maxLength={80} value={form.city} onChange={event => update('city', event.target.value)} />
        </label>
        <label>
          İlçe
          <input maxLength={80} value={form.district} onChange={event => update('district', event.target.value)} />
        </label>
        <label>
          Teslimat adresi
          <textarea required={!pickup} maxLength={300} rows={3} value={form.address} onChange={event => update('address', event.target.value)} />
        </label>
        <fieldset>
          <legend>Fatura tipi</legend>
          <label>
            <input type="radio" name="invoice" checked={form.invoiceType === 'Bireysel'} onChange={() => setForm(current => ({ ...current, invoiceType: 'Bireysel' }))} />
            Bireysel
          </label>
          <label>
            <input type="radio" name="invoice" checked={form.invoiceType === 'Kurumsal'} onChange={() => setForm(current => ({ ...current, invoiceType: 'Kurumsal' }))} />
            Kurumsal
          </label>
        </fieldset>
        {form.invoiceType === 'Kurumsal' && (
          <>
            <label>
              Ünvan
              <input required maxLength={200} value={form.companyTitle} onChange={event => setForm(current => ({ ...current, companyTitle: event.target.value }))} />
            </label>
            <label>
              Vergi / TCKN
              <input required maxLength={11} value={form.taxId} onChange={event => setForm(current => ({ ...current, taxId: event.target.value }))} />
            </label>
          </>
        )}
        <fieldset>
          <legend>Ödeme tipi</legend>
          <label>
            <input type="radio" name="payment" checked={form.paymentMethod === 'Kapıda Ödeme'} onChange={() => setForm(current => ({ ...current, paymentMethod: 'Kapıda Ödeme' }))} />
            Kapıda Ödeme
          </label>
          <label>
            <input type="radio" name="payment" checked={form.paymentMethod === 'Havale-EFT'} onChange={() => setForm(current => ({ ...current, paymentMethod: 'Havale-EFT' }))} />
            Havale-EFT
          </label>
          <label>
            <input type="radio" name="payment" checked={form.paymentMethod === 'Kredi Kartı'} onChange={() => setForm(current => ({ ...current, paymentMethod: 'Kredi Kartı' }))} />
            Kredi Kartı
          </label>
        </fieldset>
        {form.paymentMethod === 'Havale-EFT' && appearance?.bankAccountInfo && (
          <aside className="store-iban-panel" aria-label="Havale bilgisi">
            <strong>Havale / EFT bilgisi</strong>
            <p>{appearance.bankAccountInfo}</p>
          </aside>
        )}
        {!pickup && shipping && shipping.freeShippingThreshold > 0 && (
          <div className="store-shipping store-checkout-shipping">
            <div className="store-shipping-bar" aria-hidden="true">
              <span style={{ width: `${Math.min(100, (cart.total / shipping.freeShippingThreshold) * 100)}%` }} />
            </div>
            <p>
              {cart.total >= shipping.freeShippingThreshold
                ? 'Bu siparişte kargo ücretsiz'
                : `Ücretsiz kargoya ${money(shipping.freeShippingThreshold - cart.total)} TL kaldı`}
            </p>
          </div>
        )}
        <div className="store-gift">
          <label>
            <input
              type="checkbox"
              checked={cart.wantGiftPackage}
              onChange={event => cart.setWantGiftPackage(event.target.checked)}
            />
            Hediye paketi istiyorum
          </label>
          {cart.wantGiftPackage && (
            <label>
              Hediye notu
              <textarea
                maxLength={120}
                rows={3}
                value={cart.giftNote}
                placeholder="Kartınıza yazılacak kısa not"
                onChange={event => cart.setGiftNote(event.target.value)}
              />
            </label>
          )}
        </div>
        <label>
          İndirim kuponu
          <input id="coupon-code" maxLength={40} value={couponCode} onChange={event => { setCouponCode(event.target.value); setAppliedCode(''); setDiscount(0); }} />
        </label>
        <button type="button" onClick={applyCoupon}>Kuponu uygula</button>
        <ul className="store-checkout-lines">
          {cart.lines.map(line => (
            <li key={line.slug}>
              <span>{line.name} × {line.quantity}</span>
              <strong>{money(line.salePrice * line.quantity)} TL</strong>
            </li>
          ))}
        </ul>
        {discount > 0 && <p>Kupon indirimi −{money(discount)} TL</p>}
        {shippingFee > 0 && <p>Kargo {money(shippingFee)} TL</p>}
        <p className="store-price">Ödenecek {money(Math.max(0, cart.total - discount) + shippingFee)} TL</p>
        <button type="submit" disabled={saving}>Siparişi ver</button>
      </form>
    </section>
  );
}
