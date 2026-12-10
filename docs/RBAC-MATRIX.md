# RBAC — Rol × Modül Matrisi

Kaynak kod: `src/Application/Common/Security/RoleSets.cs` (rol kümeleri), `AuthorizationPolicies.cs` (endpoint politikaları).
İki katman: endpoint grubu `RequireAuthorization(nameof(RoleSets.X))` ve request `[Authorize(Roles = RoleSets.X)]`.
Mimari test: `tests/Application.UnitTests/Common/Security/RequestAuthorizationTests.cs`. Functional test: `tests/Application.FunctionalTests/Identity/RbacApiTests.cs`.

## Rol kümeleri

| Küme | Administrator | StockClerk | Finance | B2CManager | Kullanım |
|---|---|---|---|---|---|
| `Admin` | ✔ | | | | Firma profili, personel ve rol yönetimi |
| `Dashboard` | ✔ | | ✔ | | Patron karar ekranı |
| `InventoryRead` / `AllStaff` | ✔ | ✔ | ✔ | ✔ | Stok kartı, kategori, depo, ürün arama (okuma) |
| `InventoryWrite` | ✔ | ✔ | | | Stok tanımları yazma |
| `StockMovements` | ✔ | ✔ | | | Stok fişleri, sayım, fire, iade |
| `StockReports` | ✔ | ✔ | ✔ | | Stok ekstresi, envanter değeri, stok defteri |
| `PriceLists` | ✔ | ✔ | ✔ | | Alış/satış fiyat listeleri |
| `PartiesRead` | ✔ | | ✔ | ✔ | Müşteri/tedarikçi okuma |
| `PartiesWrite` | ✔ | | ✔ | | Cari yazma, tahsilat, ödeme, açılış bakiyesi |
| `Finance` | ✔ | | ✔ | | Kasa kapanışı, e-arşiv, finans raporları |
| `Channels` | ✔ | | | ✔ | Pazaryeri, kanal fiyatı, kampanya, sipariş yazma, B2C yönetimi |
| `OrdersRead` | ✔ | ✔ | | ✔ | Sipariş havuzu, paketleme, sipariş Excel |
| `Settlements` | ✔ | | ✔ | ✔ | Pazaryeri hakedişleri (Sprint 8.3) |
| `StoreSales` | ✔ | ✔ | ✔ | | Mağaza satış fişi (Sprint 5) |
| `Authenticated` (politika) | oturum | oturum | oturum | oturum | `/api/Staff/me`, `/api/Staff/me/password`, `/api/Users/logout` (parola değişmeli kullanıcı yalnız bunları çağırır) |

## Endpoint grupları

| Grup | Politika | Grup | Politika |
|---|---|---|---|
| CompanyProfile | Admin | Staff (liste, personel ekleme, rol atama, parola sıfırlama) | Admin |
| Staff/me, Users/logout | Authenticated | Dashboard | Dashboard |
| StockCards, StockCategories, Categories, Products, Warehouses | InventoryRead | StockEntries, StockAdjustments | StockMovements |
| StockLedger, Reports | StockReports | PriceLists | PriceLists |
| Customers, Suppliers | PartiesRead | CashCloses, EArchiveInvoices | Finance |
| B2CAdmin, Campaigns, ChannelPrices, IntegrationLogs, MarketplaceCredentials, MarketplaceMappings | Channels | Orders, MarketplaceOrders, PackingLabels | OrdersRead |
| Storefront | Anonim grup; kimlik `[PortalAuthorize]` + `IPortalUser` (Sprint 1.5) | B2CIntegration | Anonim + `X-B2C-Api-Key` (Sprint 1.6) |
| StoreSales | StoreSales | MockMarketplaces | Yalnızca Development |
| MarketplaceSettlements | Settlements | SaleReturns | StockMovements |
| Setup | Admin | MigrationChecks | Finance |

## Request bazında matris

| Modül | Request | Rol kümesi |
|---|---|---|
| Company | `GetCompanyProfileQuery` | `Admin` |
| Company | `UpdateCompanyProfileCommand` | `Admin` |
| Company | `UpdateCompanySeriesInput` | `Admin` |
| Dashboard | `GetOwnerDashboardQuery` | `Dashboard` |
| Migration | `CompareMigrationBalancesQuery` | `Finance` |
| Migration | `GetMigrationBalanceTemplateQuery` | `Finance` |
| Migration | `GetMigrationChecksQuery` | `Finance` |
| Finance/CashCloses | `CloseCashDayCommand` | `Finance` |
| Finance/CashCloses | `GetCashCloseHistoryQuery` | `Finance` |
| Finance/CashCloses | `GetCashCloseQuery` | `Finance` |
| Finance/EArchive | `CancelEArchiveInvoiceCommand` | `Finance` |
| Finance/EArchive | `GetEArchiveCredentialsQuery` | `Finance` |
| Finance/EArchive | `GetEArchivePoolQuery` | `Finance` |
| Finance/EArchive | `IssueEArchiveInvoicesCommand` | `Finance` |
| Finance/EArchive | `SaveEArchiveCredentialCommand` | `Finance` |
| Finance/ExpenseCards | `DeleteExpenseCardCommand` | `Finance` |
| Finance/ExpenseCards | `GetExpenseCardFormQuery` | `Finance` |
| Finance/ExpenseCards | `GetExpenseCardsQuery` | `Finance` |
| Finance/ExpenseCards | `SaveExpenseCardCommand` | `Finance` |
| Finance/FinanceDocuments | `DeleteFinanceDocumentCommand` | `Finance` |
| Finance/FinanceDocuments | `GetFinanceDocumentQuery` | `Finance` |
| Finance/FinanceDocuments | `GetFinanceDocumentsQuery` | `Finance` |
| Finance/FinanceDocuments | `PostFinanceDocumentCommand` | `Finance` |
| Finance/FinanceDocuments | `SaveFinanceDocumentCommand` | `Finance` |
| Sales/StoreSales | `SaveStoreSaleCommand` | `StoreSales` |
| Sales/StoreSales | `PostStoreSaleCommand` | `StoreSales` |
| Sales/StoreSales | `DeleteStoreSaleCommand` | `StoreSales` |
| Sales/StoreSales | `GetStoreSalesQuery` | `StoreSales` |
| Sales/StoreSales | `GetStoreSaleQuery` | `StoreSales` |
| Sales/StoreSales | `SearchStoreSaleItemsQuery` | `StoreSales` |
| Sales/StoreSales | `GetStoreSaleFormQuery` | `StoreSales` |
| Inventory/PriceLists | `CopyPriceListCommand` | `PriceLists` |
| Inventory/PriceLists | `CreatePriceListCommand` | `PriceLists` |
| Inventory/PriceLists | `DeletePriceListCommand` | `PriceLists` |
| Inventory/PriceLists | `GetPriceListDetailQuery` | `PriceLists` |
| Inventory/PriceLists | `GetPriceListsQuery` | `PriceLists` |
| Inventory/PriceLists | `UpdatePriceListCommand` | `PriceLists` |
| Inventory/Products | `AddProductImageCommand` | `InventoryWrite` |
| Inventory/Products | `LookupProductsQuery` | `InventoryRead` |
| Inventory/Products | `SetProductCoverImageCommand` | `InventoryWrite` |
| Inventory/StockAdjustments | `GetStockLedgerQuery` | `StockReports` |
| Inventory/StockAdjustments | `RecordStockCountBatchCommand` | `StockMovements` |
| Inventory/StockAdjustments | `RecordStockCountCommand` | `StockMovements` |
| Inventory/StockAdjustments | `RecordWasteCommand` | `StockMovements` |
| Inventory/StockCards | `AddSalesPlaceCommand` | `InventoryWrite` |
| Inventory/StockCards | `AddStockCardPriceCommand` | `InventoryWrite` |
| Inventory/StockCards | `AddSupplyPlaceCommand` | `InventoryWrite` |
| Inventory/StockCards | `AttachStockCardBarcodeCommand` | `InventoryWrite` |
| Inventory/StockCards | `CreateStockCardCommand` | `InventoryWrite` |
| Inventory/StockCards | `GetBundleComponentsQuery` | `InventoryRead` |
| Inventory/StockCards | `GetSalesPlacesQuery` | `InventoryRead` |
| Inventory/StockCards | `GetStockCardDetailQuery` | `InventoryRead` |
| Inventory/StockCards | `GetStockCardFormQuery` | `InventoryRead` |
| Inventory/StockCards | `GetStockCardPricesQuery` | `InventoryRead` |
| Inventory/StockCards | `GetStockCardsQuery` | `InventoryRead` |
| Inventory/StockCards | `GetSupplyPlacesQuery` | `InventoryRead` |
| Inventory/StockCards | `UpdateStockCardCommand` | `InventoryWrite` |
| Inventory/StockCategories | `CreateStockCategoryCommand` | `InventoryWrite` |
| Inventory/StockCategories | `DeleteStockCategoryCommand` | `InventoryWrite` |
| Inventory/StockCategories | `GetStockCategoriesQuery` | `InventoryRead` |
| Inventory/StockCategories | `UpdateStockCategoryCommand` | `InventoryWrite` |
| Inventory/StockEntries | `CreateStockEntryCommand` | `StockMovements` |
| Inventory/StockEntries | `GetStockEntriesQuery` | `StockMovements` |
| Inventory/StockEntries | `GetStockEntryLookupsQuery` | `StockMovements` |
| Inventory/StockEntries | `GetStockEntryQuery` | `StockMovements` |
| Inventory/StockEntries | `ParseStockEntryExcelQuery` | `StockMovements` |
| Inventory/StockEntries | `PostStockEntryCommand` | `StockMovements` |
| Inventory/Warehouses | `DeleteWarehouseCommand` | `InventoryWrite` |
| Inventory/Warehouses | `GetWarehousesQuery` | `InventoryRead` |
| Inventory/Warehouses | `SaveWarehouseCommand` | `InventoryWrite` |
| Parties/Customers | `CreateCustomerCommand` | `PartiesWrite` |
| Parties/Customers | `DeleteCustomerCommand` | `PartiesWrite` |
| Parties/Customers | `GetCustomerDetailQuery` | `PartiesRead` |
| Parties/Customers | `GetCustomerFormQuery` | `PartiesRead` |
| Parties/Customers | `GetCustomersQuery` | `PartiesRead` |
| Parties/Customers | `RecordCustomerCollectionCommand` | `PartiesWrite` |
| Parties/Customers | `RecordCustomerOpeningBalanceCommand` | `PartiesWrite` |
| Parties/Customers | `SearchCustomersQuery` | `PartiesRead` |
| Parties/Customers | `UpdateCustomerCommand` | `PartiesWrite` |
| Parties/Suppliers | `CreateSupplierCommand` | `PartiesWrite` |
| Parties/Suppliers | `DeleteSupplierCommand` | `PartiesWrite` |
| Parties/Suppliers | `GetSupplierDetailQuery` | `PartiesRead` |
| Parties/Suppliers | `GetSupplierFormQuery` | `PartiesRead` |
| Parties/Suppliers | `GetSuppliersQuery` | `PartiesRead` |
| Parties/Suppliers | `RecordSupplierOpeningBalanceCommand` | `PartiesWrite` |
| Parties/Suppliers | `RecordSupplierPaymentCommand` | `PartiesWrite` |
| Parties/Suppliers | `UpdateSupplierCommand` | `PartiesWrite` |
| Reports/Queries | `GetCustomerBalancesQuery` | `Finance` |
| Reports/Queries | `GetCustomerExtractQuery` | `Finance` |
| Reports/Queries | `GetInventoryValuationQuery` | `StockReports` |
| Reports/Queries | `GetSalesProfitQuery` | `Finance` |
| Reports/Queries | `GetStockExtractQuery` | `StockReports` |
| Reports/Queries | `GetSupplierBalancesQuery` | `Finance` |
| Reports/Queries | `GetSupplierExtractQuery` | `Finance` |
| Sales/Campaigns | `DeleteCampaignCommand` | `Channels` |
| Sales/Campaigns | `GetCampaignQuery` | `Channels` |
| Sales/Campaigns | `GetCampaignsQuery` | `Channels` |
| Sales/Campaigns | `GetNewArrivalProductsQuery` | `Channels` |
| Sales/Campaigns | `GetSlowMovingProductsQuery` | `Channels` |
| Sales/Campaigns | `SaveCampaignCommand` | `Channels` |
| Sales/ChannelPrices | `GetChannelPricesQuery` | `Channels` |
| Sales/ChannelPrices | `PreviewChannelPricesCommand` | `Channels` |
| Sales/ChannelPrices | `SaveChannelPricesCommand` | `Channels` |
| Sales/Marketplace | `DeleteMarketplaceCredentialCommand` | `Channels` |
| Sales/Marketplace | `GetIntegrationLogsQuery` | `Channels` |
| Sales/Marketplace | `GetMarketplaceCredentialsQuery` | `Channels` |
| Sales/Marketplace | `GetMarketplaceMappingsQuery` | `Channels` |
| Sales/Marketplace | `GetMarketplaceOrdersQuery` | `OrdersRead` |
| Sales/Marketplace | `GetMarketplaceSettlementsQuery` | `Settlements` |
| Sales/Marketplace | `GetMarketplaceSyncQueueQuery` | `Channels` |
| Sales/Marketplace | `GetPackingLabelsQuery` | `OrdersRead` |
| Sales/Returns | `CreateSaleReturnCommand` | `StockMovements` |
| Sales/Returns | `GetReturnableSalesQuery` | `StockMovements` |
| Sales/Returns | `GetSaleReturnSourceQuery` | `StockMovements` |
| Sales/Marketplace | `IngestMarketplaceOrderCommand` | `Channels` |
| Sales/Marketplace | `SetMarketplaceOrderStatusCommand` | `Channels` |
| Sales/Marketplace | `SyncMarketplaceChannelCommand` | `Channels` |
| Sales/Marketplace | `TestMarketplaceConnectionCommand` | `Channels` |
| Sales/Marketplace | `UpsertMarketplaceCredentialCommand` | `Channels` |
| Sales/Marketplace | `UpsertMarketplaceMappingCommand` | `Channels` |
| Sales/Orders | `CreateManualOrderCommand` | `Channels` |
| Sales/Orders | `ExportOrdersExcelQuery` | `OrdersRead` |
| Sales/Orders | `GetOrderAvailabilityQuery` | `OrdersRead` |
| Sales/Orders | `GetOrderExcelTemplateQuery` | `OrdersRead` |
| Sales/Orders | `ImportOrdersExcelCommand` | `Channels` |
| Sales/Storefront | `BulkUpdateB2CCatalogCommand` | `Channels` |
| Sales/Storefront | `ConfirmB2CTransferCommand` | `Channels` |
| Sales/Storefront | `CreateB2CCouponCommand` | `Channels` |
| Sales/Storefront | `ExportB2CCatalogExcelQuery` | `Channels` |
| Sales/Storefront | `GetB2CCatalogQuery` | `Channels` |
| Sales/Storefront | `GetB2CCouponsQuery` | `Channels` |
| Sales/Storefront | `GetB2CCustomersQuery` | `Channels` |
| Sales/Storefront | `GetB2CIntegrationLogsQuery` | `Channels` |
| Sales/Storefront | `GetB2CIntegrationQuery` | `Channels` |
| Sales/Storefront | `GetB2COrdersQuery` | `Channels` |
| Sales/Storefront | `GetB2CSettingsQuery` | `Channels` |
| Sales/Storefront | `GetB2CStorefrontCategoriesQuery` | `Channels` |
| Sales/Storefront | `GetB2CSystemParametersQuery` | `Channels` |
| Sales/Storefront | `GetCarriersQuery` | `Channels` |
| Sales/Storefront | `ImportB2CCatalogExcelCommand` | `Channels` |
| Sales/Storefront | `PreviewB2CIntegrationQueryCommand` | `Channels` |
| Sales/Storefront | `ResolveB2CReturnRequestCommand` | `Channels` |
| Sales/Storefront | `SaveB2CCatalogItemCommand` | `Channels` |
| Sales/Storefront | `SaveB2CStorefrontCategoryCommand` | `Channels` |
| Sales/Storefront | `SaveCarrierCommand` | `Channels` |
| Sales/Storefront | `SaveStorefrontPriceCommand` | `Channels` |
| Sales/Storefront | `SetB2CCouponActiveCommand` | `Channels` |
| Sales/Storefront | `SetB2COrderCarrierCommand` | `Channels` |
| Sales/Storefront | `UpdateB2CIntegrationCommand` | `Channels` |
| Sales/Storefront | `UpdateB2CSettingsCommand` | `Channels` |
| Sales/Storefront | `UpdateB2CSystemParametersCommand` | `Channels` |
| Setup | `GetSetupProgressQuery` | `Admin` |

Portal request'leri (Sprint 1.5):

| Koruma | Request'ler |
|---|---|
| `[PortalAuthorize(StorefrontCustomer)]` — token + DB'de müşteri | Hesap profili, adresler, siparişlerim, iptal/iade, favoriler |
| Anonim (mimari testte açık liste) | Vitrin giriş/kayıt, katalog okuma, kupon, misafir checkout, takip, sipariş iptali, kart ödeme dönüşü |
| Anonim + `X-B2C-Api-Key` (SHA-256 özet, sabit zamanlı) | `SyncB2CProductsExternal`, `GetB2CIntegrationSchemaInfo` |

Portal request'leri müşteri id'si taşımaz; kimlik yalnızca `IPortalUser`'dan okunur.
