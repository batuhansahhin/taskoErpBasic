# Performans ölçümü — v1.0 (Sprint 10.1)

Hedef: her ana liste ucu **≤ 500 ms** (uygulamanın "yavaş istek" eşiği, `PerformanceBehaviour`).

## Nasıl ölçülür

```
dotnet test tests/Application.FunctionalTests --filter "TestCategory=Performance" --logger "console;verbosity=detailed"
```

Test (`tests/Application.FunctionalTests/Performance/ListEndpointPerformanceTests.cs`) geçici SQLite veritabanını aşağıdaki hacimle doldurur, her ucu bir kez ısıtır ve üç ölçümün ortancasını alır. Hedefi aşan veya 200 dönmeyen uç testi düşürür. Tohumlama yaklaşık 4 dakika sürdüğü için test normal koşuda atlanır (`Explicit`).

Hacim: 2.000 stok kartı, 1.000 müşteri, 200 tedarikçi, 1.500 giriş fişi (3 satır), 2.000 veresiye mağaza satışı (2 satır), 2.000 tahsilat makbuzu.

## Sonuç (10.12.2026, SQLite, geliştirici makinesi)

| Uç | Süre (ms) |
|---|---:|
| `/api/StockCards` | 23 |
| `/api/Customers` | 10 |
| `/api/Suppliers` | 3 |
| `/api/StockEntries?documentType=ManualEntry` | 18 |
| `/api/StoreSales` | 88 |
| `/api/FinanceDocuments` | 20 |
| `/api/FinanceDocuments?documentType=Collection` | 18 |
| `/api/StockLedger?page=1&pageSize=50` | 15 |
| `/api/PartyTransactions` | 21 |
| `/api/Reports/inventory` | 39 |
| `/api/Reports/sales-profit` | 18 |
| `/api/Reports/customer-balances` | 50 |
| `/api/Reports/supplier-balances` | 3 |
| `/api/Reports/customer-extract` | 5 |
| `/api/Reports/stock-extract` | 5 |
| `/api/CashAccounts` | 8 |
| `/api/e-archive-invoices?invoiced=false` | 97 |
| `/api/Dashboard` | 15 |
| `/api/SaleReturns/sales` | 5 |

Tüm uçlar hedefin içinde; sorgu veya indeks değişikliği gerekmedi.

## Sınırlar

- Ölçüm SQLite üzerindedir. Canlı SQL Server süresi farklı olur; canlıya geçişte aynı uçlar gerçek veriyle tarayıcıdan (Ağ sekmesi) veya API günlüğündeki `Tasko Long Running Request` uyarılarıyla izlenir.
- Listeler sunucuda sayfalanmaz (stok hareket listesi hariç); ekran sayfalaması istemcidedir. Hacim bu ölçümün birkaç katına çıkarsa önce `/api/StoreSales` ve e-arşiv havuzu sunucu sayfalamasına alınır.
