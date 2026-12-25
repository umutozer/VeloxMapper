---
title: "Davranış Farkları"
description: "AutoMapper ile VeloxMapper arasındaki bilinen çalışma zamanı farklarını, her birinin etkisini ve geçişte yapmanız gerekenleri inceleyin."
section: migration
order: 40
---

# Davranış Farkları

VeloxMapper, AutoMapper'ın belgelenmiş davranışlarının büyük çoğunluğunu aynen uygular. Bu sayfa, aynı kodun farklı sonuç verebildiği durumları listeler. Geçişten önce her maddeyi kod tabanınızla karşılaştırın.

## Özet

| # | Konu | AutoMapper | VeloxMapper | Etki |
| --- | --- | --- | --- | --- |
| 1 | [Tanımlanmamış tür çifti](#1-tanımlanmamış-tür-çiftleri) | "Missing type map" hatası | Konvansiyonla örtük eşler; `CreateMissingTypeMaps = false` ile AutoMapper gibi | Hata yerine sonuç |
| 2 | [`ProjectTo` ve resolver'lar](#2-projectto-içinde-resolver-ve-converter-kuralları) | Aynı adlı kaynak üye yoksa hata fırlatır | Üyeyi projeksiyondan çıkarır, uyarı loglar; `CreateMissingTypeMaps = false` ile AutoMapper gibi | Üye varsayılan değerde kalır |
| 3 | [Sorgu null yayılımı](#3-sorgularda-null-yayılımı) | Varsayılan kapalı | Varsayılan açık | Farklı SQL |
| 4 | [`Items` erişimi](#4-opts-olmadan-items-erişimi) | Seçenek yoksa hata | Boş sözlük | Hata yerine boş sözlük |
| 5 | [Value transformer ve null](#5-value-transformerlar-ve-null) | Transformer çalışabilir | `null` korunur | Transformer çalışmaz |
| 6 | [Rekürsif `ProjectTo`](#6-rekürsif-modellerde-projectto) | Derinlik sınırı olmadan ifade üretir | `MaxDepth` ister | Açıklayıcı hata |
| 7 | [Çok derin nesne grafiği](#7-çok-derin-nesne-grafikleri) | Kendine referans veren eşlemelerde varsayılan derinlik sınırı; altı `null` | Kırpmaz; `VeloxMappingDepthException` fırlatır | Sessiz kırpma yerine hata |
| 8 | [İstisnalar](#değişen-istisna-türleri-ve-mesajlar) | `AutoMapper*Exception` | `Velox*Exception`, Türkçe mesaj | `catch` blokları |
| 9 | [Desteklenmeyen API'ler](#desteklenmeyen-apiler) | Var | Yok | Elle yeniden yazım |

> **6.3.0 ile kaldırılan farklar** (AutoMapper 14.0.0 ile aynı girdiler yan yana koşturularak doğrulandı):
> `MapFrom` ifadelerinde null güvenliği kuralı; ara nesne `null` iken boş olabilen hedefin (`int?`, `enum?`) `null` kalması;
> kaynak türü aynı olan `Include` / `IncludeBase` tanımlarında yönlendirme yapılmaması; özel `MapFrom` verilmiş düzleşen üyenin
> `ReverseMap` ile ters açılması; `ProjectTo`'da çözücülü üyenin aynı adlı kaynak alanından yansıtılması; iç içe DTO'nun
> kaynağı `null` ise null yayılımı kapalıyken de `null` dönmesi. Ayrıntı: [Sürüm Notları](./changelog.md).
>
> **6.1.0 ile kaldırılan fark:** Resolver, converter veya action içinden `context.Mapper.Map(...)` çağrıldığında dış çağrının bağlamı
> (`Items`, `State`, `ConstructServicesUsing`, referans önbelleği) artık AutoMapper'daki gibi iç çağrıya aktarılır.

## 1. Tanımlanmamış tür çiftleri

**AutoMapper:** Kök veya iç içe bir tür çifti için `CreateMap` tanımı yoksa çalışma zamanında "Missing type map configuration or unsupported mapping" hatası fırlatır.

**VeloxMapper:** Varsayılan olarak tanımsız tür çiftlerini konvansiyonlarla (aynı ad, flattening, koleksiyon) örtük olarak eşler. `AssertConfigurationIsValid()` da bu iç içe örtük eşlemeleri hata saymaz.

```csharp
var configuration = new MapperConfiguration(cfg =>
{
    cfg.CreateMap<Order, OrderDto>();
    // CreateMap<OrderLine, OrderLineDto>() tanımlanmadı
});

var dto = configuration.CreateMapper().Map<OrderDto>(order);
// AutoMapper: AutoMapperMappingException
// VeloxMapper: dto.Lines konvansiyonla eşlenir
```

**Katı kip (6.3.0):** AutoMapper davranışını isterseniz `CreateMissingTypeMaps` ayarını kapatın:

```csharp
var configuration = new MapperConfiguration(cfg =>
{
    cfg.CreateMissingTypeMaps = false;
    cfg.CreateMap<Order, OrderDto>();
});

configuration.CreateMapper().Map<OrderDto>(order);
// VeloxMappingException: Eşleme tanımı eksik (missing type map): OrderLine -> OrderLineDto. ...
```

Katı kipte:

- Tanımsız bir nesne çifti (kök ya da iç içe) eşlenmek istendiğinde `VeloxMappingException` fırlatılır. AutoMapper'daki gibi hata, çift gerçekten eşlenirken oluşur: boş bir liste ya da `null` bir iç nesne hata vermez.
- `AssertConfigurationIsValid()` iç içe tanımsız çiftleri de bildirir.
- Atanabilir türler (aynı tür dahil), koleksiyonlar, sözlükler, enum ve yerleşik dönüşümler ile sözlük / `ExpandoObject` eşlemeleri tanım gerektirmez.
- `ProjectTo` içinde tanımsız iç içe çift `VeloxProjectionException` fırlatır; [2. maddedeki](#2-projectto-içinde-resolver-ve-converter-kuralları) atlanan üyeler de hataya döner.

**Ne yapmalısınız:** AutoMapper ile birebir aynı davranış için katı kipi açın. Varsayılan kipte kalacaksanız, bir testin "Missing type map" hatası beklediği durumları güncelleyin; `AssertConfigurationIsValid()` açıkça tanımlanmış eşlemelerin her üyesini yine doğrular.

## 2. ProjectTo içinde resolver ve converter kuralları

**AutoMapper:** `IValueResolver`, `IValueConverter` veya `MapFrom((src, dest) => ...)` gibi fonksiyon tabanlı kurallar sorguya çevrilemez. Hedef üyeyle ad kuralıyla eşleşen bir kaynak üye varsa kuralı yok sayıp o üyeyi yansıtır; yoksa hata fırlatır.

**VeloxMapper:** Aynı adlı kaynak üye varsa AutoMapper gibi o üyeyi yansıtır (6.3.0; önceki sürümlerde üye atlanıyordu). Yoksa üyeyi projeksiyondan çıkarır ve `Warning` seviyesinde bir teşhis kaydı yazar:

```text
ProjectTo: 'ViewedBy' üyesi özel resolver/converter kullandığı için projeksiyona dahil edilmedi.
```

Kayıt, `ILoggerFactory` varsa `VeloxMapper` kategorisine, `cfg.DiagnosticsSink` tanımlıysa ona gider. İlgili DTO üyesi varsayılan değerinde kalır. Katı kipte (`cfg.CreateMissingTypeMaps = false`) üye atlanmaz; AutoMapper'daki gibi hata (`VeloxProjectionException`) fırlatılır.

**Ne yapmalısınız:** `ProjectTo` ile kullanılan eşlemelerde ifade tabanlı `MapFrom(s => ...)` kullanın. Bir üye yalnızca bellekte hesaplanabiliyorsa `ProjectTo` sonrasında ayrıca doldurun veya o sorgu için `Map` kullanın. Geçişten sonra logları `ProjectTo:` önekli uyarılar için tarayın.

## 3. Sorgularda null yayılımı

**AutoMapper:** `EnableNullPropagationForQueryMapping` varsayılan olarak `false`'tur.

**VeloxMapper:** Varsayılan `true`'dur. `ProjectTo` ifadesinde ara navigasyon üyeleri null-güvenli okunur (ör. `Customer` null ise `CustomerEmail` için `null` döner). Bu, bazı sağlayıcılarda üretilen SQL'e `CASE WHEN` ifadeleri ekleyebilir.

**Ne yapmalısınız:** Üretilen SQL'i [Geçiş Rehberi](./migration-guide.md#projectto-sorgularını-karşılaştırın)'ndeki gibi karşılaştırın. AutoMapper ile aynı ifadeyi üretmek için:

```csharp
cfg.EnableNullPropagationForQueryMapping = false;
```

## 4. opts olmadan Items erişimi

**AutoMapper:** `Map` çağrısında `opts` verilmeden bir resolver içinde `context.Items` okunursa hata fırlatır.

**VeloxMapper:** Boş bir sözlük oluşturup döndürür. `context.TryGetItems(out var items)` her iki kütüphanede de vardır ve sözlüğün daha önce oluşturulup oluşturulmadığını bildirir.

**Ne yapmalısınız:** Genellikle bir şey yapmanız gerekmez. `Items` erişiminin hata vermesine dayanan bir mantık varsa `TryGetItems` kullanın.

## 5. Value transformer'lar ve null

**AutoMapper:** `ValueTransformers` ile tanımlanan dönüşüm, değer `null` olsa da çalışabilir.

**VeloxMapper:** Transformer'lar `null` değerlere uygulanmaz; `null` olduğu gibi korunur.

```csharp
cfg.ValueTransformers.Add<string>(s => s.Trim());
// Kaynak null ise hedef null kalır; s.Trim() çağrılmaz.
```

**Ne yapmalısınız:** `null` değeri başka bir değere çeviren bir transformer kullanıyorsanız (ör. `s => s ?? ""`), bunun yerine üye düzeyinde `NullSubstitute("")` veya `ForAllPropertyMaps` ile toplu `NullSubstitute` kullanın.

## 6. Rekürsif modellerde ProjectTo

**AutoMapper:** Kendine referans veren modellerde (`Category.Parent`, `Employee.Manager`) `MaxDepth` tanımlanmamışsa derinlik sınırı olmadan ifade üretmeye çalışır.

**VeloxMapper:** Açıklayıcı bir `VeloxProjectionException` fırlatır:

```text
Category -> CategoryDto projeksiyonu kendini tekrar eden (rekürsif) bir model içeriyor.
Sonsuz sorgu üretimini önlemek için CreateMap(...).MaxDepth(n) tanımlayın.
```

**Ne yapmalısınız:** Eşlemeye `MaxDepth` ekleyin:

```csharp
CreateMap<Category, CategoryDto>().MaxDepth(3);
```

Bellek içi `Map` çağrılarında bu sınır gerekmez: döngüsel tür grafiklerinde `PreserveReferences` otomatik açılır ve döngü yeniden eşlenmez. Döngü içermeyen çok derin grafikler için bir sonraki maddeye bakın.

## 7. Çok derin nesne grafikleri

Döngü içermeyen ama çok derin bir grafik (binlerce kat iç içe nesne) özyinelemeli eşlemede iş parçacığının yığınını tüketir. .NET'te yığın taşması yakalanamaz ve süreci sonlandırır.

**AutoMapper:** Güvenlik düzeltmesini içeren sürümlerde (GHSA-rvv3-g6hj-g44x / CVE-2026-32933 ve devamı) kendine referans veren eşlemelere varsayılan bir `MaxDepth` uygular; sınırın altındaki katlar hedefte sessizce `null` olur.

**VeloxMapper:** Veriyi kendiliğinden kırpmaz. 6.2.0'dan itibaren her iç içe eşleme adımında kalan yığın denetlenir; yığın tükenmek üzereyse eşleme kesilir ve yakalanabilir bir `VeloxMappingDepthException` fırlatılır. Öngörülebilir bir katta hata almak için `cfg.MaxMappingDepth = n` tanımlanabilir (varsayılan kapalı).

```csharp
var configuration = new MapperConfiguration(cfg =>
{
    cfg.MaxMappingDepth = 64;
    cfg.CreateMap<Category, CategoryDto>();
});

// 65 kat derin bir kategori zinciri:
// AutoMapper (düzeltilmiş sürüm): 64. kattan sonrası null, hata yok
// VeloxMapper: VeloxMappingDepthException
```

**Ne yapmalısınız:** AutoMapper'ın varsayılan kırpmasına güvenen kodunuz varsa aynı sonucu almak için ilgili eşlemeye açıkça `MaxDepth(n)` ekleyin. Güvenilmeyen girdi eşleyen uç noktalarda `VeloxMappingDepthException` yakalayıp isteği reddedin. Ayrıntı: [Döngüsel Referanslar](./circular-references.md#çok-derin-grafikler).

## Değişen istisna türleri ve mesajlar

| Durum | AutoMapper | VeloxMapper |
| --- | --- | --- |
| Eşleme sırasında hata (ör. resolver istisnası) | `AutoMapperMappingException` | `VeloxMappingException` |
| `AssertConfigurationIsValid()` başarısız | `AutoMapperConfigurationException` | `VeloxValidationException` |
| Aynı tür çifti iki kez tanımlandı | `DuplicateTypeMapConfigurationException` | `VeloxConfigurationException` |
| Hedef türün kurucusu seçilemedi | `AutoMapperMappingException` / `AutoMapperConfigurationException` | `VeloxAmbiguousConstructorException` |
| `ProjectTo` ifadesi üretilemedi | `AutoMapperMappingException` | `VeloxProjectionException` |
| Nesne grafiği çok derin | Karşılığı yok (sessiz kırpma) | `VeloxMappingDepthException` (`VeloxMappingException` türevi) |

Tüm VeloxMapper istisnaları `VeloxMapper.Exceptions` namespace'indeki `VeloxException` sınıfından türer. Mesajlar Türkçedir ve tür ile üye bilgisini içerir; örneğin bir resolver hata fırlattığında:

```text
Eşleştirme hatası: Order -> OrderDto (üye: ViewedBy). InvalidOperationException: ...
```

Asıl istisna `InnerException` özelliğindedir. `VeloxException` türevleri sarmalanmaz; doğrudan fırlatılır.

**Ne yapmalısınız:** `catch` bloklarını yeni türlere güncelleyin ([geçiş betiği](./migration-script.md) bunu otomatik yapar). İstisna **mesajını** karşılaştıran testler veya kodlar varsa güncelleyin; mesaj metinleri sürümler arasında sabit kabul edilmemelidir.

## Desteklenmeyen API'ler

| API | Kaynak | Alternatif |
| --- | --- | --- |
| `UseAsDataSource(...)` | `AutoMapper.Extensions.ExpressionMapping` | DTO üzerinden sorgu yazmak yerine varlık üzerinde filtreleyip `ProjectTo` kullanın. |
| `EqualityComparison(...)` | `AutoMapper.Collection` | Koleksiyonlar Clear + Add ile eşlenir. Anahtara göre güncelleme için [Mevcut Nesneye Eşleme](./map-to-existing.md#koleksiyonları-anahtara-göre-güncelleme) sayfasındaki deseni kullanın. |
| `cfg.Internal()` | AutoMapper iç API'si | `cfg.ForAllMaps(...)` ve `cfg.ForAllPropertyMaps(...)` |
| `INamingConvention` ile özel isimlendirme kuralı | AutoMapper | `VeloxMapper.Abstractions.ICustomNamingConvention` uygulayın (`Normalize`); bkz. [İsimlendirme Kuralları](./naming-conventions.md#özel-kural-yazmak). |
| `CreateMap<Source, IDestination>()` ile arayüz hedefine eşleme | AutoMapper çalışma zamanında arayüzü uygulayan bir proxy sınıfı üretir | Somut bir hedef tür tanımlayın ve `Include` / `As<T>()` ile yönlendirin. |
| `cfg.EnableEnumMappingValidation()` | `AutoMapper.Extensions.EnumMapping` | Çağrıyı kaldırın; `ConvertUsingEnumMapping` tanımları yapılandırma sırasında doğrulanır. |
| Arayüz proxy'leri (`AsProxy`) | AutoMapper | Hedef soyut tür veya arayüz ise somut bir tür belirtin (`As<T>()`, `Include`, `ConstructUsing`). `[AutoMap(..., AsProxy = true)]` derlenir ancak proxy üretmez. |

[Geçiş betiği](./migration-script.md) bu kullanımları bulduğunda uyarı verir.

## Aynı kalan davranışlar

Aşağıdaki davranışlar AutoMapper ile aynıdır ve VeloxMapper test paketinde doğrulanmıştır:

- Büyük/küçük harfe duyarsız ad eşleştirme, çok seviyeli flattening, `GetX()` metotlarının `X` üyesine eşlenmesi
- `ReverseMap` ile `MapFrom` kurallarının ve flattening'in tersine çevrilmesi
- Enum eşleme: önce ada, bulunamazsa sayısal değere göre
- Yerleşik tür dönüşümleri (string, sayısal türler, `Nullable`, implicit/explicit operatörler)
- `Map(source, destination)` ile iç nesnelerin ve koleksiyon örneklerinin korunması
- Kurucu seçimi, record desteği, `ForCtorParam`
- `Include` / `IncludeBase` / `IncludeAllDerived` ile kalıtım ve çalışma zamanı türüne göre seçim
- `Condition` üçüncü parametresi ile PATCH deseni
- Resolver/converter/action içinden `context.Mapper.Map(...)` çağrısında `Items`, `State` ve servis fabrikasının iç çağrıya aktarılması
- Profil düzeyinde konvansiyon ayarları

Ayrıntılar için [Temel Kavramlar](./configuration.md) bölümüne bakın.
