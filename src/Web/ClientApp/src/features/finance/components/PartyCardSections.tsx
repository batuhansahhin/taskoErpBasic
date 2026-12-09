import type { ReactNode } from 'react';
import { CButton, CButtonGroup, CCard, CCardBody, CFormCheck, CFormInput, CFormLabel, CFormSelect, CFormTextarea } from '@coreui/react';
import { Plus, Trash2 } from 'lucide-react';
import type { PartyAddressType, PartyContactType, PartyKind, PaymentMethod, RiskLimitAction } from '../../../shared/api/enums';
import type {
  PartyAddress,
  PartyBankAccount,
  PartyContact,
  PartyContactPerson,
  PartyContract,
  PartyInfoNote,
} from '../api/financeApi';

/** Kart formunun düzenlenebilir hali; sayılar input için metin tutulur. */
export type PartyCardDraft = {
  code: string;
  accountCategory: string;
  accountType: string;
  partyKind: PartyKind;
  title: string;
  firstName: string;
  lastName: string;
  taxOffice: string;
  taxNumber: string;
  sector: string;
  usedOnInvoice: boolean;
  onlineReconciliation: boolean;
  isEInvoiceTaxpayer: boolean;
  isEDespatchTaxpayer: boolean;
  eInvoiceUrnPostCode: string;
  mersisNo: string;
  spendingUnitTaxNumber: string;
  salesNote: string;
  isActive: boolean;
  paymentTermDays: string;
  defaultPaymentMethod: PaymentMethod | '';
  discountRate: string;
  vatExempt: boolean;
  salesPriceListId: string;
  purchasePriceListId: string;
  note: string;
  addresses: PartyAddress[];
  contacts: PartyContact[];
  contactPersons: PartyContactPerson[];
  bankAccounts: PartyBankAccount[];
  infoNotes: PartyInfoNote[];
  contracts: PartyContract[];
  creditLimit: string;
  riskLimitAction: RiskLimitAction;
  isBlacklisted: boolean;
  isDealer: boolean;
  dealerCode: string;
  dealerPassword: string;
};

export type PriceListOption = { id: number; label: string };

type SectionProps = {
  draft: PartyCardDraft;
  patch: (next: Partial<PartyCardDraft>) => void;
};

const addressTypeLabels: Record<PartyAddressType, string> = { Invoice: 'Fatura adresi', Delivery: 'Sevk adresi' };
const contactTypeLabels: Record<PartyContactType, string> = { Mobile: 'Cep telefonu', Phone: 'Telefon', Email: 'E-posta' };
const paymentLabels: Record<PaymentMethod, string> = { Cash: 'Nakit', Card: 'Kredi kartı', Credit: 'Veresiye (açık hesap)', Transfer: 'Havale / EFT' };

export function Field({ id, label, children, hint }: { id: string; label: string; children: ReactNode; hint?: string }) {
  return (
    <div>
      <CFormLabel htmlFor={id}>{label}</CFormLabel>
      {children}
      {hint && <div className="form-text">{hint}</div>}
    </div>
  );
}

function replaceAt<T>(list: T[], index: number, next: Partial<T>): T[] {
  return list.map((item, position) => (position === index ? { ...item, ...next } : item));
}

function removeAt<T>(list: T[], index: number): T[] {
  return list.filter((_, position) => position !== index);
}

function SectionHeader({ title, addLabel, onAdd, addId }: { title: string; addLabel: string; onAdd: () => void; addId: string }) {
  return (
    <div className="d-flex align-items-center justify-content-between">
      <h3 className="h6 mb-0">{title}</h3>
      <CButton id={addId} type="button" size="sm" color="light" className="tasko-btn-outline" onClick={onAdd}>
        <Plus size={14} aria-hidden="true" />
        <span>{addLabel}</span>
      </CButton>
    </div>
  );
}

function RemoveButton({ label, onClick }: { label: string; onClick: () => void }) {
  return (
    <CButton type="button" size="sm" color="light" className="tasko-btn-outline" aria-label={label} title={label} onClick={onClick}>
      <Trash2 size={14} aria-hidden="true" />
    </CButton>
  );
}

/** Referans karttaki Evet/Hayır (ya da Aktif/Pasif) düğme çifti. */
export function ChoiceToggle({ id, label, value, onChange, yes = 'Evet', no = 'Hayır' }: {
  id: string;
  label: string;
  value: boolean;
  onChange: (value: boolean) => void;
  yes?: string;
  no?: string;
}) {
  return (
    <div>
      <CFormLabel id={`${id}-label`}>{label}</CFormLabel>
      <div>
        <CButtonGroup id={id} size="sm" role="radiogroup" aria-labelledby={`${id}-label`} className="tasko-choice-toggle">
          <CButton type="button" role="radio" aria-checked={value} color={value ? 'primary' : 'light'} className={value ? undefined : 'tasko-btn-outline'} onClick={() => onChange(true)}>{yes}</CButton>
          <CButton type="button" role="radio" aria-checked={!value} color={!value ? 'primary' : 'light'} className={!value ? undefined : 'tasko-btn-outline'} onClick={() => onChange(false)}>{no}</CButton>
        </CButtonGroup>
      </div>
    </div>
  );
}

const quarter = 'col-lg-3 col-sm-6';

const addressTextKeys: (keyof PartyAddress)[] = ['city', 'district', 'neighbourhood', 'street', 'buildingNo', 'doorNo', 'freeText', 'postalCode'];

export function IdentitySection({ draft, patch, codeReadOnly, codeHint, showActive, kindLabel }: SectionProps & {
  codeReadOnly: boolean;
  codeHint?: string;
  showActive: boolean;
  kindLabel: string;
}) {
  const isPerson = draft.partyKind === 'Person';
  return (
    <div className="d-flex flex-column gap-4">
      <div className="row g-3">
        <div className={quarter}>
          <Field id="party-card-code" label="Kod" hint={codeHint}>
            <CFormInput id="party-card-code" size="sm" value={draft.code} readOnly={codeReadOnly} onChange={event => patch({ code: event.target.value })} />
          </Field>
        </div>
        <div className={quarter}>
          <Field id="party-card-category" label="Kategori" hint="Varsayılan: 000 veya 120.01">
            <CFormInput id="party-card-category" size="sm" maxLength={16} value={draft.accountCategory} onChange={event => patch({ accountCategory: event.target.value })} />
          </Field>
        </div>
        <div className={quarter}>
          <Field id="party-card-kind" label={kindLabel}>
            <CFormSelect id="party-card-kind" size="sm" value={draft.partyKind} onChange={event => patch({ partyKind: event.target.value === 'Person' ? 'Person' : 'Company' })}>
              <option value="Company">Şirket</option>
              <option value="Person">Kişi</option>
            </CFormSelect>
          </Field>
        </div>
        <div className={quarter}>
          <Field id="party-card-account-type" label="Cari Tipi">
            <CFormSelect id="party-card-account-type" size="sm" value={draft.accountType} onChange={event => patch({ accountType: event.target.value })}>
              <option value="">Seçiniz</option>
              <option value="Alıcı">Alıcı</option>
              <option value="Satıcı">Satıcı</option>
              <option value="Alıcı + Satıcı">Alıcı + Satıcı</option>
            </CFormSelect>
          </Field>
        </div>
        {showActive && (
          <div className={quarter}>
            <ChoiceToggle id="party-card-active" label="Durum" yes="Aktif" no="Pasif" value={draft.isActive} onChange={isActive => patch({ isActive })} />
          </div>
        )}

        {isPerson ? (
          <>
            <div className="col-sm-6">
              <Field id="party-card-first-name" label="Ad">
                <CFormInput id="party-card-first-name" size="sm" maxLength={80} required value={draft.firstName} onChange={event => patch({ firstName: event.target.value })} />
              </Field>
            </div>
            <div className="col-sm-6">
              <Field id="party-card-last-name" label="Soyad">
                <CFormInput id="party-card-last-name" size="sm" maxLength={80} required value={draft.lastName} onChange={event => patch({ lastName: event.target.value })} />
              </Field>
            </div>
          </>
        ) : (
          <div className="col-12">
            <Field id="party-card-title" label="Ünvan">
              <CFormInput id="party-card-title" size="sm" maxLength={200} required value={draft.title} onChange={event => patch({ title: event.target.value })} />
            </Field>
          </div>
        )}

        <div className={quarter}>
          <Field id="party-card-tax-office" label="Vergi Dairesi">
            <CFormInput id="party-card-tax-office" size="sm" maxLength={80} value={draft.taxOffice} onChange={event => patch({ taxOffice: event.target.value })} />
          </Field>
        </div>
        <div className={quarter}>
          <Field id="party-card-tax-number" label={isPerson ? 'TC Kimlik No' : 'VKN'} hint={isPerson ? '11 hane' : '10 hane'}>
            <CFormInput
              id="party-card-tax-number"
              size="sm"
              inputMode="numeric"
              required
              pattern={isPerson ? '\\d{11}' : '\\d{10}'}
              maxLength={isPerson ? 11 : 10}
              value={draft.taxNumber}
              onChange={event => patch({ taxNumber: event.target.value.replace(/\D/g, '') })}
            />
          </Field>
        </div>
        <div className={quarter}>
          <Field id="party-card-sector" label="Sektör">
            <CFormInput id="party-card-sector" size="sm" maxLength={80} value={draft.sector} onChange={event => patch({ sector: event.target.value })} />
          </Field>
        </div>
        <div className={quarter}>
          <ChoiceToggle id="party-card-online-reconciliation" label="Online Mutabakat" value={draft.onlineReconciliation} onChange={onlineReconciliation => patch({ onlineReconciliation })} />
        </div>
        <div className={quarter}>
          <ChoiceToggle id="party-card-used-on-invoice" label="Faturada Kullanılır" value={draft.usedOnInvoice} onChange={usedOnInvoice => patch({ usedOnInvoice })} />
        </div>
        <div className={quarter}>
          <ChoiceToggle id="party-card-e-invoice" label="E-Fatura" value={draft.isEInvoiceTaxpayer} onChange={isEInvoiceTaxpayer => patch({ isEInvoiceTaxpayer })} />
        </div>
        <div className={quarter}>
          <ChoiceToggle id="party-card-e-despatch" label="E-İrsaliye" value={draft.isEDespatchTaxpayer} onChange={isEDespatchTaxpayer => patch({ isEDespatchTaxpayer })} />
        </div>
      </div>

      {/* Ek Bilgiler */}
      <div className="d-flex flex-column gap-2 pt-2 border-top">
        <h3 className="h6 mb-0">Ek Bilgiler</h3>
        <div className="row g-3">
          <div className="col-lg-4 col-sm-6">
            <Field id="party-card-urn" label="E-Fatura URN Posta Kodu">
              <CFormInput id="party-card-urn" size="sm" maxLength={120} placeholder="urn:mail:defaultpk@..." value={draft.eInvoiceUrnPostCode} onChange={event => patch({ eInvoiceUrnPostCode: event.target.value })} />
            </Field>
          </div>
          <div className="col-lg-4 col-sm-6">
            <Field id="party-card-mersis" label="Mersis No">
              <CFormInput id="party-card-mersis" size="sm" maxLength={32} value={draft.mersisNo} onChange={event => patch({ mersisNo: event.target.value })} />
            </Field>
          </div>
          <div className="col-lg-4 col-sm-6">
            <Field id="party-card-spending-vkn" label="Harcama Birimi VKN">
              <CFormInput id="party-card-spending-vkn" size="sm" maxLength={20} inputMode="numeric" value={draft.spendingUnitTaxNumber} onChange={event => patch({ spendingUnitTaxNumber: event.target.value.replace(/\D/g, '') })} />
            </Field>
          </div>
          <div className="col-12">
            <Field id="party-card-sales-note" label="Satış Notu">
              <CFormTextarea id="party-card-sales-note" rows={2} maxLength={1000} value={draft.salesNote} onChange={event => patch({ salesNote: event.target.value })} />
            </Field>
          </div>
        </div>
      </div>

      <PrimaryInvoiceAddress draft={draft} patch={patch} />
    </div>
  );
}

/** Genel Bilgiler'de birincil fatura adresi; diğer adresler Adresler sekmesinde. */
function PrimaryInvoiceAddress({ draft, patch }: SectionProps) {
  const index = draft.addresses.findIndex(item => item.addressType === 'Invoice' && item.isPrimary);
  const address = index >= 0 ? draft.addresses[index] : null;
  const text = (key: keyof PartyAddress) => (address ? (address[key] as string | null | undefined) ?? '' : key === 'country' ? 'Türkiye' : '');
  const change = (key: keyof PartyAddress, value: string) => {
    if (index >= 0) {
      const next = { ...draft.addresses[index], [key]: value };
      const empty = addressTextKeys.every(name => !((next[name] as string | null | undefined) ?? '').trim());
      // Boşaltılan genel sekme adresi kaydı "il ya da serbest adres zorunlu" hatasına düşürmesin.
      patch({ addresses: empty ? removeAt(draft.addresses, index) : replaceAt(draft.addresses, index, { [key]: value }) });
    } else {
      patch({ addresses: [...draft.addresses, { ...blankAddress('Invoice', true), [key]: value }] });
    }
  };
  const input = (key: keyof PartyAddress, label: string, maxLength: number, col = quarter) => (
    <div className={col}>
      <Field id={`party-invoice-${key}`} label={label}>
        <CFormInput id={`party-invoice-${key}`} size="sm" maxLength={maxLength} value={text(key)} onChange={event => change(key, event.target.value)} />
      </Field>
    </div>
  );

  return (
    <div className="d-flex flex-column gap-2">
      <h3 className="h6 mb-0">Fatura Adresi</h3>
      <small className="text-body-secondary">Birincil fatura adresi; sevk ve ek adresler Adresler sekmesinde.</small>
      <div className="row g-3">
        {input('country', 'Ülke', 60)}
        {input('city', 'İl', 80)}
        {input('district', 'İlçe', 80)}
        {input('neighbourhood', 'Mahalle / Semt', 120)}
        {input('street', 'Cadde / Sokak', 160, 'col-lg-6')}
        {input('buildingNo', 'Dış Kapı No', 20)}
        {input('doorNo', 'İç Kapı No', 20)}
        {input('freeText', 'Serbest Adres', 500, 'col-lg-9')}
        {input('postalCode', 'Posta Kodu', 10)}
      </div>
    </div>
  );
}

const blankAddress = (addressType: PartyAddressType, isPrimary: boolean): PartyAddress => ({
  addressType,
  isPrimary,
  country: 'Türkiye',
  city: '',
  district: '',
  neighbourhood: '',
  street: '',
  buildingNo: '',
  doorNo: '',
  freeText: '',
  postalCode: '',
});

export function AddressesSection({ draft, patch }: SectionProps) {
  const list = draft.addresses;
  const setList = (addresses: PartyAddress[]) => patch({ addresses });
  const add = () => setList([...list, blankAddress('Invoice', !list.some(item => item.addressType === 'Invoice'))]);
  const makePrimary = (index: number) => {
    const type = list[index].addressType;
    setList(list.map((item, position) => (item.addressType === type ? { ...item, isPrimary: position === index } : item)));
  };
  const text = (index: number, key: keyof PartyAddress) => (list[index][key] as string | null | undefined) ?? '';

  return (
    <div className="d-flex flex-column gap-3">
      <SectionHeader title="Adresler" addLabel="Adres Ekle" addId="party-address-add" onAdd={add} />
      <small className="text-body-secondary">Her adres tipinde tek birincil adres olur. Birincil adres mal kabul ve satış belgelerine otomatik gelir.</small>
      {list.length === 0 && <div className="text-body-secondary small">Adres yok.</div>}
      {list.map((address, index) => {
        const id = (name: string) => `party-address-${index}-${name}`;
        const input = (name: keyof PartyAddress, label: string, maxLength: number, col = 'col-sm-6') => (
          <div className={col}>
            <Field id={id(name)} label={label}>
              <CFormInput id={id(name)} size="sm" maxLength={maxLength} value={text(index, name)} onChange={event => setList(replaceAt(list, index, { [name]: event.target.value }))} />
            </Field>
          </div>
        );
        return (
          <CCard key={index} className="border">
            <CCardBody className="d-flex flex-column gap-3">
              <div className="d-flex align-items-end gap-2 flex-wrap">
                <div className="flex-grow-1">
                  <Field id={id('type')} label="Adres tipi">
                    <CFormSelect
                      id={id('type')}
                      size="sm"
                      value={address.addressType}
                      onChange={event => {
                        const addressType: PartyAddressType = event.target.value === 'Delivery' ? 'Delivery' : 'Invoice';
                        const isPrimary = !list.some((item, position) => position !== index && item.addressType === addressType && item.isPrimary);
                        setList(replaceAt(list, index, { addressType, isPrimary }));
                      }}
                    >
                      {(Object.keys(addressTypeLabels) as PartyAddressType[]).map(type => <option key={type} value={type}>{addressTypeLabels[type]}</option>)}
                    </CFormSelect>
                  </Field>
                </div>
                <CFormCheck
                  type="radio"
                  id={id('primary')}
                  name={`party-address-primary-${address.addressType}`}
                  label="Birincil"
                  checked={address.isPrimary}
                  onChange={() => makePrimary(index)}
                />
                <RemoveButton label="Adresi sil" onClick={() => setList(removeAt(list, index))} />
              </div>
              <div className="row g-3">
                {input('country', 'Ülke', 60, 'col-sm-4')}
                {input('city', 'İl', 80, 'col-sm-4')}
                {input('district', 'İlçe', 80, 'col-sm-4')}
                {input('neighbourhood', 'Mahalle / Semt', 120)}
                {input('street', 'Cadde / Sokak', 160)}
                {input('buildingNo', 'Dış kapı no', 20, 'col-sm-4')}
                {input('doorNo', 'İç kapı no', 20, 'col-sm-4')}
                {input('postalCode', 'Posta kodu', 10, 'col-sm-4')}
                {input('freeText', 'Serbest adres', 500, 'col-12')}
              </div>
            </CCardBody>
          </CCard>
        );
      })}
    </div>
  );
}

export function ContactsSection({ draft, patch }: SectionProps) {
  const contacts = draft.contacts;
  const persons = draft.contactPersons;
  return (
    <div className="d-flex flex-column gap-4">
      <div className="d-flex flex-column gap-3">
        <SectionHeader
          title="İletişim"
          addLabel="İletişim Ekle"
          addId="party-contact-add"
          onAdd={() => patch({ contacts: [...contacts, { contactType: 'Mobile', value: '' }] })}
        />
        {contacts.length === 0 && <div className="text-body-secondary small">İletişim bilgisi yok.</div>}
        {contacts.map((contact, index) => (
          <div key={index} className="d-flex align-items-end gap-2">
            <div style={{ minWidth: '10rem' }}>
              <Field id={`party-contact-${index}-type`} label="Tip">
                <CFormSelect
                  id={`party-contact-${index}-type`}
                  size="sm"
                  value={contact.contactType}
                  onChange={event => patch({ contacts: replaceAt(contacts, index, { contactType: event.target.value as PartyContactType }) })}
                >
                  {(Object.keys(contactTypeLabels) as PartyContactType[]).map(type => <option key={type} value={type}>{contactTypeLabels[type]}</option>)}
                </CFormSelect>
              </Field>
            </div>
            <div className="flex-grow-1">
              <Field id={`party-contact-${index}-value`} label="Bilgi">
                <CFormInput
                  id={`party-contact-${index}-value`}
                  size="sm"
                  required
                  maxLength={120}
                  type={contact.contactType === 'Email' ? 'email' : 'tel'}
                  value={contact.value}
                  onChange={event => patch({ contacts: replaceAt(contacts, index, { value: event.target.value }) })}
                />
              </Field>
            </div>
            <RemoveButton label="İletişimi sil" onClick={() => patch({ contacts: removeAt(contacts, index) })} />
          </div>
        ))}
      </div>

      <div className="d-flex flex-column gap-3">
        <SectionHeader
          title="Yetkili kişiler"
          addLabel="Yetkili Ekle"
          addId="party-person-add"
          onAdd={() => patch({ contactPersons: [...persons, { fullName: '', department: '', role: '', phone: '', mobilePhone: '', email: '', isActive: true }] })}
        />
        {persons.length === 0 && <div className="text-body-secondary small">Yetkili kişi yok.</div>}
        {persons.map((person, index) => (
          <CCard key={index} className="border">
            <CCardBody className="d-flex align-items-end gap-2 flex-wrap">
              <div className="row g-3 flex-grow-1">
                <div className="col-sm-4">
                  <Field id={`party-person-${index}-name`} label="Ad soyad">
                    <CFormInput id={`party-person-${index}-name`} size="sm" required maxLength={120} value={person.fullName} onChange={event => patch({ contactPersons: replaceAt(persons, index, { fullName: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <Field id={`party-person-${index}-dept`} label="Bölüm">
                    <CFormInput id={`party-person-${index}-dept`} size="sm" maxLength={80} value={person.department ?? ''} onChange={event => patch({ contactPersons: replaceAt(persons, index, { department: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <Field id={`party-person-${index}-role`} label="Görev">
                    <CFormInput id={`party-person-${index}-role`} size="sm" maxLength={80} value={person.role ?? ''} onChange={event => patch({ contactPersons: replaceAt(persons, index, { role: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <Field id={`party-person-${index}-phone`} label="Telefon">
                    <CFormInput id={`party-person-${index}-phone`} size="sm" type="tel" maxLength={32} value={person.phone ?? ''} onChange={event => patch({ contactPersons: replaceAt(persons, index, { phone: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <Field id={`party-person-${index}-mobile`} label="Cep Telefonu">
                    <CFormInput id={`party-person-${index}-mobile`} size="sm" type="tel" maxLength={32} value={person.mobilePhone ?? ''} onChange={event => patch({ contactPersons: replaceAt(persons, index, { mobilePhone: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <Field id={`party-person-${index}-email`} label="E-posta">
                    <CFormInput id={`party-person-${index}-email`} size="sm" type="email" maxLength={120} value={person.email ?? ''} onChange={event => patch({ contactPersons: replaceAt(persons, index, { email: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <ChoiceToggle id={`party-person-${index}-active`} label="Durum" yes="Aktif" no="Pasif" value={person.isActive !== false} onChange={isActive => patch({ contactPersons: replaceAt(persons, index, { isActive }) })} />
                </div>
              </div>
              <RemoveButton label="Yetkiliyi sil" onClick={() => patch({ contactPersons: removeAt(persons, index) })} />
            </CCardBody>
          </CCard>
        ))}
      </div>
    </div>
  );
}

function formatTl(value: number) {
  return `${Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} TL`;
}

export function TermsSection({ draft, patch, isCustomer, salesLists, purchaseLists, dealer, riskSummary }: SectionProps & {
  isCustomer: boolean;
  salesLists: PriceListOption[];
  purchaseLists: PriceListOption[];
  dealer?: ReactNode;
  riskSummary?: { balance: number; openOrderTotal: number };
}) {
  const listSelect = (id: string, label: string, value: string, options: PriceListOption[], key: 'salesPriceListId' | 'purchasePriceListId') => (
    <div className="col-sm-6">
      <Field id={id} label={label}>
        <CFormSelect id={id} size="sm" value={value} onChange={event => patch({ [key]: event.target.value })}>
          <option value="">Seçilmedi</option>
          {options.map(option => <option key={option.id} value={String(option.id)}>{option.label}</option>)}
        </CFormSelect>
      </Field>
    </div>
  );

  const limitNum = Number(draft.creditLimit || 0);
  const totalRisk = (riskSummary?.balance ?? 0) + (riskSummary?.openOrderTotal ?? 0);
  const remainingLimit = limitNum > 0 ? limitNum - totalRisk : null;

  return (
    <div className="d-flex flex-column gap-4">
      <div className="row g-3">
        <div className="col-sm-4">
          <Field id="party-terms-days" label="Vade (gün)">
            <CFormInput id="party-terms-days" size="sm" type="number" min="0" max="365" step="1" value={draft.paymentTermDays} onChange={event => patch({ paymentTermDays: event.target.value })} />
          </Field>
        </div>
        <div className="col-sm-4">
          <Field id="party-terms-method" label="Ödeme şekli">
            <CFormSelect id="party-terms-method" size="sm" value={draft.defaultPaymentMethod} onChange={event => patch({ defaultPaymentMethod: event.target.value as PaymentMethod | '' })}>
              <option value="">Seçilmedi</option>
              {(Object.keys(paymentLabels) as PaymentMethod[]).map(method => <option key={method} value={method}>{paymentLabels[method]}</option>)}
            </CFormSelect>
          </Field>
        </div>
        <div className="col-sm-4">
          <Field id="party-terms-discount" label="Cari iskonto (%)">
            <CFormInput id="party-terms-discount" size="sm" type="number" min="0" max="100" step="0.01" value={draft.discountRate} onChange={event => patch({ discountRate: event.target.value })} />
          </Field>
        </div>
        <div className="col-sm-4">
          <ChoiceToggle id="party-terms-vat-exempt" label="KDV Uygulanmaz" value={draft.vatExempt} onChange={vatExempt => patch({ vatExempt })} />
        </div>
        {listSelect('party-terms-sales-list', 'Satış fiyat listesi', draft.salesPriceListId, salesLists, 'salesPriceListId')}
        {listSelect('party-terms-purchase-list', 'Alış fiyat listesi', draft.purchasePriceListId, purchaseLists, 'purchasePriceListId')}
      </div>

      {isCustomer && (
        <>
          <div className="d-flex flex-column gap-3 pt-2 border-top">
            <h3 className="h6 mb-0">Risk & Limit Yönetimi</h3>
            <div className="row g-3">
              <div className="col-sm-4">
                <Field id="customer-credit-limit" label="Risk limiti (TL)" hint="0 ise sınır uygulanmaz.">
                  <CFormInput id="customer-credit-limit" size="sm" type="number" min="0" step="0.01" value={draft.creditLimit} onChange={event => patch({ creditLimit: event.target.value })} />
                </Field>
              </div>
              <div className="col-sm-4">
                <Field id="customer-risk-action" label="Risk limiti aşıldığında">
                  <CFormSelect id="customer-risk-action" size="sm" value={draft.riskLimitAction} onChange={event => patch({ riskLimitAction: event.target.value === 'Block' ? 'Block' : 'Warn' })}>
                    <option value="Warn">Uyar</option>
                    <option value="Block">Engelle</option>
                  </CFormSelect>
                </Field>
              </div>
              <div className="col-sm-4">
                <ChoiceToggle id="customer-blacklisted" label="Kara Liste" value={draft.isBlacklisted} onChange={isBlacklisted => patch({ isBlacklisted })} />
              </div>
            </div>

            {riskSummary && (
              <CCard className="border bg-body-tertiary">
                <CCardBody className="py-2 px-3">
                  <div className="small fw-semibold mb-2">Risk Özeti (TL)</div>
                  <div className="row g-2 small">
                    <div className="col-sm-3">
                      <div className="text-body-secondary">Mevcut Bakiye</div>
                      <div className="fw-semibold">{formatTl(riskSummary.balance)}</div>
                    </div>
                    <div className="col-sm-3">
                      <div className="text-body-secondary">Açık Sipariş Toplamı</div>
                      <div className="fw-semibold">{formatTl(riskSummary.openOrderTotal)}</div>
                    </div>
                    <div className="col-sm-3">
                      <div className="text-body-secondary">Toplam Risk</div>
                      <div className="fw-semibold">{formatTl(totalRisk)}</div>
                    </div>
                    <div className="col-sm-3">
                      <div className="text-body-secondary">Kalan Limit</div>
                      <div className={`fw-semibold ${remainingLimit !== null && remainingLimit < 0 ? 'text-danger' : ''}`}>
                        {remainingLimit === null ? 'Limitsiz' : formatTl(remainingLimit)}
                      </div>
                    </div>
                  </div>
                </CCardBody>
              </CCard>
            )}
          </div>
          {dealer && <div className="pt-2 border-top d-flex flex-column gap-3">{dealer}</div>}
        </>
      )}
    </div>
  );
}

export function BankSection({ draft, patch }: SectionProps) {
  const banks = draft.bankAccounts;
  return (
    <div className="d-flex flex-column gap-3">
      <SectionHeader title="Banka bilgileri" addLabel="Banka Ekle" addId="party-bank-add" onAdd={() => patch({ bankAccounts: [...banks, { bankName: '', branchName: '', iban: '', isActive: true }] })} />
      {banks.length === 0 && <div className="text-body-secondary small">Banka bilgisi yok.</div>}
      {banks.map((bank, index) => (
        <CCard key={index} className="border">
          <CCardBody className="d-flex align-items-end gap-2 flex-wrap">
            <div className="row g-3 flex-grow-1">
              <div className="col-sm-4">
                <Field id={`party-bank-${index}-name`} label="Banka Adı">
                  <CFormInput id={`party-bank-${index}-name`} size="sm" required maxLength={80} value={bank.bankName} onChange={event => patch({ bankAccounts: replaceAt(banks, index, { bankName: event.target.value }) })} />
                </Field>
              </div>
              <div className="col-sm-4">
                <Field id={`party-bank-${index}-branch`} label="Şube">
                  <CFormInput id={`party-bank-${index}-branch`} size="sm" maxLength={80} value={bank.branchName ?? ''} onChange={event => patch({ bankAccounts: replaceAt(banks, index, { branchName: event.target.value }) })} />
                </Field>
              </div>
              <div className="col-sm-4">
                <ChoiceToggle id={`party-bank-${index}-active`} label="Durum" yes="Aktif" no="Pasif" value={bank.isActive !== false} onChange={isActive => patch({ bankAccounts: replaceAt(banks, index, { isActive }) })} />
              </div>
              <div className="col-12">
                <Field id={`party-bank-${index}-iban`} label="IBAN">
                  <CFormInput
                    id={`party-bank-${index}-iban`}
                    size="sm"
                    required
                    maxLength={34}
                    placeholder="TR00 0000 0000 0000 0000 0000 00"
                    value={bank.iban}
                    onChange={event => patch({ bankAccounts: replaceAt(banks, index, { iban: event.target.value.toUpperCase() }) })}
                  />
                </Field>
              </div>
            </div>
            <RemoveButton label="Banka bilgisini sil" onClick={() => patch({ bankAccounts: removeAt(banks, index) })} />
          </CCardBody>
        </CCard>
      ))}
    </div>
  );
}

export function NotesSection({ draft, patch }: SectionProps) {
  const infoNotes = draft.infoNotes;
  const contracts = draft.contracts;
  const todayIso = new Date().toISOString().slice(0, 10);

  return (
    <div className="d-flex flex-column gap-4">
      {/* 1. Bilgi Notları alt tablosu */}
      <div className="d-flex flex-column gap-3">
        <SectionHeader
          title="Bilgi Notları"
          addLabel="Not Ekle"
          addId="party-infonote-add"
          onAdd={() => patch({
            infoNotes: [...infoNotes, { reason: '', noteDate: todayIso, staffName: '', alert: false, isActive: true, content: '' }],
          })}
        />
        {infoNotes.length === 0 && <div className="text-body-secondary small">Kayıtlı bilgi notu yok.</div>}
        {infoNotes.map((item, index) => (
          <CCard key={index} className="border">
            <CCardBody className="d-flex align-items-end gap-2 flex-wrap">
              <div className="row g-3 flex-grow-1">
                <div className="col-sm-4">
                  <Field id={`party-note-${index}-reason`} label="Arama Nedeni">
                    <CFormInput id={`party-note-${index}-reason`} size="sm" maxLength={120} value={item.reason ?? ''} onChange={event => patch({ infoNotes: replaceAt(infoNotes, index, { reason: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <Field id={`party-note-${index}-date`} label="Tarih">
                    <CFormInput id={`party-note-${index}-date`} size="sm" type="date" value={item.noteDate || todayIso} onChange={event => patch({ infoNotes: replaceAt(infoNotes, index, { noteDate: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <Field id={`party-note-${index}-staff`} label="Personel">
                    <CFormInput id={`party-note-${index}-staff`} size="sm" maxLength={120} value={item.staffName ?? ''} onChange={event => patch({ infoNotes: replaceAt(infoNotes, index, { staffName: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-4">
                  <ChoiceToggle id={`party-note-${index}-alert`} label="Uyarı" value={item.alert} onChange={alert => patch({ infoNotes: replaceAt(infoNotes, index, { alert }) })} />
                </div>
                <div className="col-sm-4">
                  <ChoiceToggle id={`party-note-${index}-active`} label="Durumu" yes="Aktif" no="Pasif" value={item.isActive !== false} onChange={isActive => patch({ infoNotes: replaceAt(infoNotes, index, { isActive }) })} />
                </div>
                <div className="col-12">
                  <Field id={`party-note-${index}-content`} label="Açıklama">
                    <CFormInput id={`party-note-${index}-content`} size="sm" maxLength={1000} value={item.content ?? ''} onChange={event => patch({ infoNotes: replaceAt(infoNotes, index, { content: event.target.value }) })} />
                  </Field>
                </div>
              </div>
              <RemoveButton label="Notu sil" onClick={() => patch({ infoNotes: removeAt(infoNotes, index) })} />
            </CCardBody>
          </CCard>
        ))}
      </div>

      {/* 2. Sözleşmeler alt tablosu */}
      <div className="d-flex flex-column gap-3 pt-2 border-top">
        <SectionHeader
          title="Sözleşmeler"
          addLabel="Sözleşme Ekle"
          addId="party-contract-add"
          onAdd={() => patch({
            contracts: [...contracts, { contractNo: '', startDate: todayIso, endDate: '', amount: 0 }],
          })}
        />
        {contracts.length === 0 && <div className="text-body-secondary small">Kayıtlı sözleşme yok.</div>}
        {contracts.map((contract, index) => (
          <CCard key={index} className="border">
            <CCardBody className="d-flex align-items-end gap-2 flex-wrap">
              <div className="row g-3 flex-grow-1">
                <div className="col-sm-3">
                  <Field id={`party-contract-${index}-no`} label="Sözleşme No">
                    <CFormInput id={`party-contract-${index}-no`} size="sm" required maxLength={60} value={contract.contractNo} onChange={event => patch({ contracts: replaceAt(contracts, index, { contractNo: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-3">
                  <Field id={`party-contract-${index}-start`} label="Başlangıç Tarihi">
                    <CFormInput id={`party-contract-${index}-start`} size="sm" type="date" value={contract.startDate ?? ''} onChange={event => patch({ contracts: replaceAt(contracts, index, { startDate: event.target.value || null }) })} />
                  </Field>
                </div>
                <div className="col-sm-3">
                  <Field id={`party-contract-${index}-end`} label="Bitiş Tarihi">
                    <CFormInput id={`party-contract-${index}-end`} size="sm" type="date" value={contract.endDate ?? ''} onChange={event => patch({ contracts: replaceAt(contracts, index, { endDate: event.target.value || null }) })} />
                  </Field>
                </div>
                <div className="col-sm-3">
                  <Field id={`party-contract-${index}-amount`} label="Sözleşme Tutarı (TL)">
                    <CFormInput id={`party-contract-${index}-amount`} size="sm" type="number" min="0" step="0.01" value={String(contract.amount ?? 0)} onChange={event => patch({ contracts: replaceAt(contracts, index, { amount: Number(event.target.value || 0) }) })} />
                  </Field>
                </div>
              </div>
              <RemoveButton label="Sözleşmeyi sil" onClick={() => patch({ contracts: removeAt(contracts, index) })} />
            </CCardBody>
          </CCard>
        ))}
      </div>

      {/* 3. Genel Not */}
      <div className="pt-2 border-top">
        <Field id="party-card-note" label="Genel Not">
          <CFormTextarea id="party-card-note" rows={3} maxLength={1000} value={draft.note} onChange={event => patch({ note: event.target.value })} />
        </Field>
      </div>
    </div>
  );
}
