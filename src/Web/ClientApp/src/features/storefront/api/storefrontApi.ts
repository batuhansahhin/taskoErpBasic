import { http } from '../../../shared/api/httpClient';
import { storefrontCheckoutAuthHeaders } from './storefrontAccountApi';

export type StorefrontCategory = {
  id: number;
  code: string;
  name: string;
};

export type StorefrontProduct = {
  id: number;
  slug: string;
  name: string;
  code: string;
  categoryId: number;
  categoryName: string;
  salePrice: number;
  compareAtPrice?: number | null;
  quantity: number;
  isFeatured?: boolean;
  isBundle?: boolean;
  displayOrder?: number;
  created?: string;
  coverImageUrl?: string | null;
  hoverImageUrl?: string | null;
  campaignName?: string | null;
};

export type StorefrontVariant = {
  id: number;
  slug: string;
  name: string;
  color: string;
  size: string;
  salePrice: number;
  compareAtPrice?: number | null;
  quantity: number;
};

export type StorefrontImage = {
  imageUrl: string;
  displayOrder: number;
  isCover: boolean;
};

export type StorefrontProductDetail = StorefrontProduct & {
  webDescription: string;
  freeShippingThreshold?: number;
  images: StorefrontImage[];
  variants: StorefrontVariant[];
  similarProducts?: StorefrontProduct[];
};

export type CheckoutPayload = {
  customerName: string;
  phone: string;
  city: string;
  district: string;
  address: string;
  paymentMethod: 'Kapıda Ödeme' | 'Havale-EFT' | 'Kredi Kartı';
  couponCode?: string;
  wantGiftPackage?: boolean;
  giftNote?: string;
  invoiceType?: 'Bireysel' | 'Kurumsal';
  taxId?: string;
  companyTitle?: string;
  addressId?: number;
  deliveryMethod?: StorefrontDeliveryMethod;
  lines: { slug: string; quantity: number }[];
};

export type CheckoutResult = {
  id: number;
  orderNumber: string;
  documentNo: string;
  total: number;
  shippingFee: number;
  discountAmount?: number;
  bankAccountInfo?: string | null;
  paymentRedirectUrl?: string | null;
  paymentStatus?: string | number | null;
};

export type CardPaymentCompleteResult = {
  orderId: number;
  orderNumber: string;
  paymentStatus: string | number;
  message?: string | null;
};

export type StorefrontDeliveryMethod = 'Cargo' | 'StorePickup';

export type StorefrontShipping = {
  shippingFee: number;
  freeShippingThreshold: number;
  storePickupEnabled?: boolean;
  storePickupAddress?: string | null;
};

export type TrackedOrderLine = {
  name: string;
  quantity: number;
  unitPrice: number;
};

export type TrackedOrderStage = {
  key: string;
  label: string;
  done: boolean;
  current: boolean;
};

export type TrackedOrder = {
  orderNumber: string;
  status: string;
  statusKey?: string;
  cargoTrackingCode?: string | null;
  deliveryMethod?: StorefrontDeliveryMethod;
  carrierName?: string | null;
  trackingUrl?: string | null;
  shippingFee: number;
  total: number;
  canCancel: boolean;
  /** Kesilmiş e-arşiv faturasının numarası ve PDF linki. */
  invoiceNo?: string | null;
  invoicePdfUrl?: string | null;
  stages?: TrackedOrderStage[];
  lines: TrackedOrderLine[];
};

export function listStorefrontCategories() {
  return http<StorefrontCategory[]>('/api/storefront/categories');
}

export function listStorefrontProducts() {
  return http<StorefrontProduct[]>('/api/storefront/products');
}

export function getStorefrontProduct(slug: string) {
  return http<StorefrontProductDetail>(`/api/storefront/products/${encodeURIComponent(slug)}`);
}

export type StorefrontAppearance = {
  title: string;
  announcementText?: string | null;
  heroBannerText?: string | null;
  logoUrl?: string | null;
  primaryColor?: string | null;
  companyName?: string;
  taxNumber?: string | null;
  taxOffice?: string | null;
  contactAddress?: string | null;
  contactPhone?: string | null;
  contactEmail?: string | null;
  aboutText?: string | null;
  deliveryReturnsText?: string | null;
  distanceSalesText?: string | null;
  kvkkText?: string | null;
  freeShippingThreshold?: number;
  bankAccountInfo?: string | null;
};

export function getStorefrontAppearance() {
  return http<StorefrontAppearance>('/api/storefront/appearance');
}

export function getStorefrontShipping() {
  return http<StorefrontShipping>('/api/storefront/shipping');
}

export function trackStorefrontOrder(orderNumber: string, phone: string) {
  return http<TrackedOrder>('/api/storefront/track-order', {
    method: 'POST',
    body: JSON.stringify({ orderNumber, phone }),
  });
}

export function cancelStorefrontOrder(orderNumber: string, phone: string) {
  return http<TrackedOrder>('/api/storefront/cancel-order', {
    method: 'POST',
    body: JSON.stringify({ orderNumber, phone }),
  });
}

export type CouponQuote = {
  code: string;
  cartTotal: number;
  discountAmount: number;
  payableGoods: number;
};

export function applyStorefrontCoupon(code: string, cartTotal: number) {
  return http<CouponQuote>('/api/storefront/apply-coupon', {
    method: 'POST',
    body: JSON.stringify({ code, cartTotal }),
  });
}

export function checkoutStorefront(body: CheckoutPayload) {
  return http<CheckoutResult>('/api/storefront/checkout', {
    method: 'POST',
    headers: storefrontCheckoutAuthHeaders(),
    body: JSON.stringify(body),
  });
}

export function completeCardPayment(body: { token?: string; orderId?: number; status?: string; providerReference?: string }) {
  return http<CardPaymentCompleteResult>('/api/storefront/payments/complete', {
    method: 'POST',
    body: JSON.stringify(body),
  });
}
