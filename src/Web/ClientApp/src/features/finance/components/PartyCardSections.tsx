import type { ReactNode } from 'react';
import { CButton, CCard, CCardBody, CFormCheck, CFormInput, CFormLabel, CFormSelect, CFormTextarea } from '@coreui/react';
import { Plus, Trash2 } from 'lucide-react';
import type { PartyAddressType, PartyContactType, PartyKind, PaymentMethod } from '../../../shared/api/enums';
import type { PartyAddress, PartyBankAccount, PartyContact, PartyContactPerson } from '../api/financeApi';

/** Kart formunun düzenlenebilir hali; sayılar input için metin tutulur. */
export type PartyCardDraft = {
  code: string;
  accountCategory: string;
  partyKind: PartyKind;
  title: string;
  firstName: string;
  lastName: string;
  taxOffice: string;
  taxNumber: string;
  usedOnInvoice: boolean;
  onlineReconciliation: boolean;
  isEInvoiceTaxpayer: boolean;
  isEDespatchTaxpayer: boolean;
  isActive: boolean;
  paymentTermDays: string;
  defaultPaymentMethod: PaymentMethod | '';
  discountRate: string;
  salesPriceListId: string;
  purchasePriceListId: string;
  note: string;
  addresses: PartyAddress[];
  contacts: PartyContact[];
  contactPersons: PartyContactPerson[];
  bankAccounts: PartyBankAccount[];
  creditLimit: string;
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

export function IdentitySection({ draft, patch, codeReadOnly, codeHint, showActive }: SectionProps & {
  codeReadOnly: boolean;
  codeHint?: string;
  showActive: boolean;
}) {
  const isPerson = draft.partyKind === 'Person';
  return (
    <div className="d-flex flex-column gap-3">
      <div className="row g-3">
        <div className="col-sm-6">
          <Field id="party-card-code" label="Kod" hint={codeHint}>
            <CFormInput id="party-card-code" size="sm" value={draft.code} readOnly={codeReadOnly} onChange={event => patch({ code: event.target.value })} />
          </Field>
        </div>
        <div className="col-sm-6">
          <Field id="party-card-category" label="Kategori">
            <CFormInput id="party-card-category" size="sm" maxLength={16} value={draft.accountCategory} onChange={event => patch({ accountCategory: event.target.value })} />
          </Field>
        </div>
      </div>
      <Field id="party-card-kind" label="Cari tipi">
        <CFormSelect id="party-card-kind" size="sm" value={draft.partyKind} onChange={event => patch({ partyKind: event.target.value === 'Person' ? 'Person' : 'Company' })}>
          <option value="Company">Şirket</option>
          <option value="Person">Kişi</option>
        </CFormSelect>
      </Field>
      {isPerson ? (
        <div className="row g-3">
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
        </div>
      ) : (
        <Field id="party-card-title" label="Ünvan">
          <CFormInput id="party-card-title" size="sm" maxLength={200} required value={draft.title} onChange={event => patch({ title: event.target.value })} />
        </Field>
      )}
      <div className="row g-3">
        <div className="col-sm-6">
          <Field id="party-card-tax-office" label="Vergi dairesi">
            <CFormInput id="party-card-tax-office" size="sm" maxLength={80} value={draft.taxOffice} onChange={event => patch({ taxOffice: event.target.value })} />
          </Field>
        </div>
        <div className="col-sm-6">
          <Field id="party-card-tax-number" label={isPerson ? 'TC kimlik no' : 'VKN'} hint={isPerson ? '11 hane' : '10 hane'}>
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
      </div>
      <div className="d-flex flex-wrap gap-3">
        <CFormCheck id="party-card-used-on-invoice" label="Faturada kullanılır" checked={draft.usedOnInvoice} onChange={event => patch({ usedOnInvoice: event.target.checked })} />
        <CFormCheck id="party-card-online-reconciliation" label="Online mutabakat" checked={draft.onlineReconciliation} onChange={event => patch({ onlineReconciliation: event.target.checked })} />
        <CFormCheck id="party-card-e-invoice" label="E-fatura mükellefi" checked={draft.isEInvoiceTaxpayer} onChange={event => patch({ isEInvoiceTaxpayer: event.target.checked })} />
        <CFormCheck id="party-card-e-despatch" label="E-irsaliye mükellefi" checked={draft.isEDespatchTaxpayer} onChange={event => patch({ isEDespatchTaxpayer: event.target.checked })} />
        {showActive && (
          <CFormCheck id="party-card-active" label="Aktif" checked={draft.isActive} onChange={event => patch({ isActive: event.target.checked })} />
        )}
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
          onAdd={() => patch({ contactPersons: [...persons, { fullName: '', role: '', phone: '', email: '' }] })}
        />
        {persons.length === 0 && <div className="text-body-secondary small">Yetkili kişi yok.</div>}
        {persons.map((person, index) => (
          <CCard key={index} className="border">
            <CCardBody className="d-flex align-items-end gap-2 flex-wrap">
              <div className="row g-3 flex-grow-1">
                <div className="col-sm-6">
                  <Field id={`party-person-${index}-name`} label="Ad soyad">
                    <CFormInput id={`party-person-${index}-name`} size="sm" required maxLength={120} value={person.fullName} onChange={event => patch({ contactPersons: replaceAt(persons, index, { fullName: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-6">
                  <Field id={`party-person-${index}-role`} label="Görev">
                    <CFormInput id={`party-person-${index}-role`} size="sm" maxLength={80} value={person.role ?? ''} onChange={event => patch({ contactPersons: replaceAt(persons, index, { role: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-6">
                  <Field id={`party-person-${index}-phone`} label="Telefon">
                    <CFormInput id={`party-person-${index}-phone`} size="sm" type="tel" maxLength={32} value={person.phone ?? ''} onChange={event => patch({ contactPersons: replaceAt(persons, index, { phone: event.target.value }) })} />
                  </Field>
                </div>
                <div className="col-sm-6">
                  <Field id={`party-person-${index}-email`} label="E-posta">
                    <CFormInput id={`party-person-${index}-email`} size="sm" type="email" maxLength={120} value={person.email ?? ''} onChange={event => patch({ contactPersons: replaceAt(persons, index, { email: event.target.value }) })} />
                  </Field>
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

export function TermsSection({ draft, patch, isCustomer, salesLists, purchaseLists, dealer }: SectionProps & {
  isCustomer: boolean;
  salesLists: PriceListOption[];
  purchaseLists: PriceListOption[];
  dealer?: ReactNode;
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

  return (
    <div className="d-flex flex-column gap-3">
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
        {listSelect('party-terms-sales-list', 'Satış fiyat listesi', draft.salesPriceListId, salesLists, 'salesPriceListId')}
        {listSelect('party-terms-purchase-list', 'Alış fiyat listesi', draft.purchasePriceListId, purchaseLists, 'purchasePriceListId')}
      </div>
      {isCustomer && (
        <>
          <Field id="customer-credit-limit" label="Kredi limiti (TL)" hint="Limit 0 ise veresiye sınırı uygulanmaz. Bayi açık hesabı limiti aşamaz.">
            <CFormInput id="customer-credit-limit" size="sm" type="number" min="0" step="0.01" value={draft.creditLimit} onChange={event => patch({ creditLimit: event.target.value })} />
          </Field>
          {dealer}
        </>
      )}
    </div>
  );
}

export function BankSection({ draft, patch }: SectionProps) {
  const banks = draft.bankAccounts;
  return (
    <div className="d-flex flex-column gap-3">
      <SectionHeader title="Banka bilgileri" addLabel="Banka Ekle" addId="party-bank-add" onAdd={() => patch({ bankAccounts: [...banks, { bankName: '', iban: '' }] })} />
      {banks.length === 0 && <div className="text-body-secondary small">Banka bilgisi yok.</div>}
      {banks.map((bank, index) => (
        <div key={index} className="d-flex align-items-end gap-2">
          <div style={{ minWidth: '12rem' }}>
            <Field id={`party-bank-${index}-name`} label="Banka">
              <CFormInput id={`party-bank-${index}-name`} size="sm" required maxLength={80} value={bank.bankName} onChange={event => patch({ bankAccounts: replaceAt(banks, index, { bankName: event.target.value }) })} />
            </Field>
          </div>
          <div className="flex-grow-1">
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
          <RemoveButton label="Banka bilgisini sil" onClick={() => patch({ bankAccounts: removeAt(banks, index) })} />
        </div>
      ))}
    </div>
  );
}

export function NotesSection({ draft, patch }: SectionProps) {
  return (
    <Field id="party-card-note" label="Bilgi notları">
      <CFormTextarea id="party-card-note" rows={6} maxLength={1000} value={draft.note} onChange={event => patch({ note: event.target.value })} />
    </Field>
  );
}
