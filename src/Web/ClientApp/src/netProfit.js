export const channelOrder = ['Store', 'Trendyol', 'Hepsiburada', 'Ciceksepeti'];

export const marketplaceDefaults = {
  commissionRate: 15,
  outgoingShippingCost: 35,
  returnShippingCost: 35,
  extraLogisticsFee: 0,
  packagingCost: 5,
  platformServiceFee: 6.99,
  withholdingTaxRate: 1,
  adCostRate: 5,
  estimatedReturnRate: 10,
  damageLossRate: 2,
};

export function blankChannel(channel) {
  return {
    channel,
    salePrice: 0,
    vatRate: 20,
    commissionRate: 0,
    outgoingShippingCost: 0,
    returnShippingCost: 0,
    extraLogisticsFee: 0,
    packagingCost: 0,
    platformServiceFee: 0,
    withholdingTaxRate: channel === 'Store' ? 0 : 1,
    adCostRate: 0,
    estimatedReturnRate: 0,
    damageLossRate: 0,
    isActive: true,
  };
}

export function blankChannels() {
  return channelOrder.map(blankChannel);
}

function round4(value) {
  if (!Number.isFinite(value)) return 0;
  const sign = value < 0 ? -1 : 1;
  const rounded = Number(Math.round(Number(`${Math.abs(value).toFixed(8)}e4`)) + 'e-4');
  return sign * rounded;
}

function vatOf(gross, vatRate) {
  const rate = vatRate / 100;
  if (!gross || !rate) return 0;
  return round4(gross - gross / (1 + rate));
}

export function numberOrZero(value) {
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : 0;
}

export function calculateNetProfit(row, unitCost) {
  const salePrice = numberOrZero(row.salePrice);
  const cost = numberOrZero(unitCost);
  const vatRate = numberOrZero(row.vatRate);
  const commission = round4(salePrice * numberOrZero(row.commissionRate) / 100);
  const commissionVat = round4(commission * 0.2);
  const platformVat = round4(numberOrZero(row.platformServiceFee) * 0.2);
  const serviceVat = round4(commissionVat + platformVat);
  const salesVat = vatOf(salePrice, vatRate);
  const purchaseVat = vatOf(cost, vatRate);
  const netVat = round4(Math.max(0, salesVat - purchaseVat - serviceVat));
  const saleExVat = vatRate === 0 ? salePrice : round4(salePrice / (1 + vatRate / 100));
  const withholding = round4(saleExVat * numberOrZero(row.withholdingTaxRate) / 100);
  const adCost = round4(salePrice * numberOrZero(row.adCostRate) / 100);
  const channelDeduction = round4(
    commission + commissionVat
    + numberOrZero(row.outgoingShippingCost)
    + numberOrZero(row.extraLogisticsFee)
    + numberOrZero(row.packagingCost)
    + numberOrZero(row.platformServiceFee) + platformVat
    + withholding
    + adCost
  );
  const returnRisk = round4(
    (numberOrZero(row.outgoingShippingCost) + numberOrZero(row.returnShippingCost) + numberOrZero(row.extraLogisticsFee) + numberOrZero(row.packagingCost))
    * numberOrZero(row.estimatedReturnRate) / 100
  );
  const returnCostCredit = round4(cost * numberOrZero(row.estimatedReturnRate) / 100);
  const damageCost = round4(cost * numberOrZero(row.damageLossRate) / 100);
  const netProfit = round4(salePrice - cost + returnCostCredit - damageCost - channelDeduction - returnRisk - netVat);
  const marginPercent = salePrice === 0 ? 0 : round4(netProfit / salePrice * 100);
  return { commission, serviceVat, withholding, adCost, channelDeduction, returnRisk, returnCostCredit, damageCost, netVat, netProfit, marginPercent };
}

export function suggestSalePrice(row, unitCost, targetProfit, targetMargin) {
  const meets = (price) => {
    const result = calculateNetProfit({ ...row, salePrice: price }, unitCost);
    if (targetProfit !== null && result.netProfit < targetProfit) return false;
    if (targetMargin !== null && result.marginPercent < targetMargin) return false;
    return true;
  };

  if (meets(0)) return 0;

  let high = 100;
  const max = 100_000_000;
  while (high < max && !meets(high / 100)) {
    high = Math.min(max, high * 2);
  }
  if (!meets(high / 100)) return null;

  let low = 0;
  while (low + 1 < high) {
    const mid = Math.floor((low + high) / 2);
    if (meets(mid / 100)) high = mid;
    else low = mid;
  }
  return high / 100;
}

export function roundUpToNinety(price) {
  const kurus = Math.round((price + Number.EPSILON) * 100) / 100;
  const whole = Math.floor(kurus + 1e-8);
  const ninety = Math.round((whole + 0.9) * 100) / 100;
  return kurus <= ninety + 1e-8 ? ninety : Math.round((whole + 1.9) * 100) / 100;
}

export function profitTone(salePrice, netProfit, marginPercent) {
  if (numberOrZero(salePrice) <= 0) return 'idle';
  if (netProfit < 0) return 'loss';
  if (marginPercent < 15) return 'warn';
  return 'ok';
}
