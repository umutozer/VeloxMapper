---
title: "Sürüm Notları"
description: "VeloxMapper sürümlerindeki yenilikleri, kırıcı değişiklikleri ve yükseltme adımlarını inceleyin."
section: resources
order: 30
---

# Sürüm Notları

Bu sayfa VeloxMapper sürümleri arasındaki değişiklikleri listeler. Sürüm numaraları [Semantic Versioning](https://semver.org) kurallarını izler: ana sürüm değişikliği kırıcı değişiklik içerir.

## 6.3.0 — 2026-12-25

AutoMapper ile davranış farklarını kapatan sürüm. Farklar, gerçek bir uygulamanın eşlemeleri AutoMapper 14.0.0 ve VeloxMapper ile yan yana koşturularak ölçüldü; aşağıdaki her madde iki kütüphanede aynı girdiyle doğrulandı. Genel API'de kırıcı değişiklik yoktur, ancak düzeltmeler eşleme sonuçlarını değiştirir; yükseltmeden önce "Davranış değişiklikleri" bölümünü okuyun.

### Davranış değişiklikleri (AutoMapper ile eşitlendi)

- **`MapFrom` ifadelerinde null güvenliği:** Kural AutoMapper ile aynı oldu. Kaynaktan başlayan üye / metot zinciri (`s.A.B`, `s.Title.ToUpper()`, `s.Items.Count(...)`, `s.Items.Where(...).Select(...)`) halka halka denetlenir; bir halka `null` ise sonuç varsayılan değerdir. Zincir olmayan ifadelerde (`s.A.Name + s.B.Name`, `int.Parse(s.Title)`, koşullu ifadeler) `NullReferenceException` ve `ArgumentNullException` yakalanıp varsayılan değere çevrilir. Etkisi:
  - Birden çok uzantı metodundan oluşan zincirlerde kaynak koleksiyon `null` iken oluşan `ArgumentNullException` giderildi.
  - `s.A.Name + "-" + s.B.Name` gibi ifadelerde `A` `null` ise sonuç artık `null` (önceden `"-b"`); `s.Task.Count + 1` sonucu `0` (önceden `1`).
  - **İç lambdalar artık korunmaz:** `s.Items.OrderBy(i => i.Owner.Name)` içinde `Owner` `null` ise `NullReferenceException` fırlar (`VeloxMappingException` içinde). Önceki sürümler `null` yazıyordu.
- **Boş olabilen hedef:** `MapFrom(s => s.Task.Status)` ya da ad kuralıyla düzleşen `TaskStatus` üyesinde ara nesne `null` ve hedef ifade türünün boş olabilen karşılığıysa (`enum?`, `int?`, `Guid?`) hedef `null` kalır; önceden türün varsayılanı (`0`, `Guid.Empty`) yazılıyordu. Mevcut hedefe eşlemede dolu değer `null` olur.
- **`Include` / `IncludeBase`, kaynak tür aynı:** `CreateMap<User, UserDto>().IncludeBase<User, UserListDto>()` tanımında `Map<UserListDto>(user)` artık `UserListDto` döndürür (önceden `UserDto`). Türetilmiş eşlemeye yalnızca kaynağın çalışma zamanı türü daha türetilmişse gidilir.
- **`ReverseMap`:** Ad kuralıyla düzleşen bir üyeye (`CompanyName ← Company.Name`) ileri yönde özel değer kaynağı verilmiş olsa da (koşullu `MapFrom`, resolver, fonksiyon) ters yönde iç nesne kurulup alan yazılır. Önceden yalnızca özel kural yokken yapılıyordu.
- **`ProjectTo`, çözücülü üye:** Resolver / converter / fonksiyon kurallı bir üyenin hedef adıyla eşleşen bir kaynak üye varsa o üye yansıtılır; önceden üye atlanıp varsayılan değerde kalıyordu.
- **`ProjectTo`, iç içe DTO:** Kaynağı `NULL` olan iç içe DTO, `EnableNullPropagationForQueryMapping = false` iken de `null` döner; önceden "Nullable object must have a value" hatası oluşuyordu.

### Eklenenler

- **`cfg.CreateMissingTypeMaps`** (varsayılan `true`): `false` verildiğinde katı kip açılır ve tanımsız tür çiftleri AutoMapper gibi hata verir (kök ve iç içe; `VeloxMappingException`), `AssertConfigurationIsValid()` iç içe tanımsız çiftleri bildirir, `ProjectTo`'da sorguya çevrilemeyen ve aynı adlı kaynak üyesi olmayan üyeler atlanmak yerine `VeloxProjectionException` fırlatır. Etkin değer `MapperConfiguration.CreateMissingTypeMaps` ile okunur. Bkz. [Davranış Farkları](./behavior-differences.md#1-tanımlanmamış-tür-çiftleri).

### Düzeltilenler

- **`ProjectTo`, null yayılımı açıkken çevrilemeyen sorgu:** İç içe projeksiyonda koleksiyon üzerinde `Where` / `Select` / `Count` içeren bir `MapFrom` (ör. `s.Tasks.Where(t => t.IsActive).Select(...).Average()`), koleksiyon gezinmesi null koşuluna sarıldığı için EF Core'da "The LINQ expression ... could not be translated" hatası veriyordu. Sonucu koleksiyon olan zincirler artık sarılmaz.

### Bilinçli bırakılan farklar

- Varsayılan kipte tanımsız tür çiftleri kendiliğinden eşlenir ve `ProjectTo`'da çevrilemeyen üyeler atlanır (AutoMapper hata verir). İkisi de `CreateMissingTypeMaps = false` ile AutoMapper davranışına geçer.

### Yükseltme

Paket sürümünü 6.3.0'a güncelleyin. `MapFrom` ifadelerinin iç lambdalarında `null` olabilen nesnelere erişiyorsanız (`i => i.Owner.Name`) açık bir null denetimi ekleyin.

## 6.2.0 — 2026-12-25

Güvenlik sürümü. Çok derin iç içe veri artık süreci düşürmez. Genel API'de kırıcı değişiklik yoktur; `MaxDepth` ile ilgili üç hata düzeltmesi davranışı değiştirir (aşağıda).

### Güvenlik

- **Derin grafikte süreç çökmesi giderildi:** Döngü içermeyen ama çok derin bir nesne grafiği (ör. binlerce kat iç içe nesne) eşlenirken VeloxMapper sınırsız özyinelemeye giriyor ve süreç yakalanamayan "Stack overflow" hatasıyla sonlanıyordu. Dışarıdan gelen veri eşleyiciye ulaşıyorsa bu bir hizmet dışı bırakma açığıdır. Artık her çalışma zamanı iç içe eşleme adımında kalan yığın denetlenir; yığın tükenmek üzereyse eşleme kesilir ve yakalanabilir bir `VeloxMappingDepthException` fırlatılır. Koruma her zaman açıktır, yapılandırma gerektirmez ve daha önce çalışan eşlemelerin sonucunu değiştirmez.
- **Etkilenen yollar:** iç içe üyeler, koleksiyon öğeleri, polimorfik eşlemeler (`Include` / `IncludeBase` / `IncludeAllDerived`), arayüz türündeki üyeler, iç içe `Dictionary<string, object>` ve `ExpandoObject` kaynakları, kurucu parametreleri (konumsal `record`; kurucu üzerinden kapanan döngüler dahil), mevcut hedefe eşleme, türsüz `Map(object, Type, Type)` ve resolver / `ConvertUsing` / `AfterMap` içinden yapılan `context.Mapper.Map` çağrıları. Etkilenen sürümler: 6.1.0 ve öncesi.
- **Etkilenmeyen yollar:** `object` türündeki üyeler ve nesne → sözlük / `ExpandoObject` hedefi (iç nesneler açılmaz, referansla atanır); Source Generator çıktısı (üretilen `MapTo...()` metotları özyineleme içermez).
- Aynı sınıftan açıklar AutoMapper için GHSA-rvv3-g6hj-g44x (CVE-2026-32933), GHSA-gpwp-5797-mjff ve GHSA-6vhm-j9h7-f9gh olarak yayımlanmıştır.

### Eklenenler

- **`VeloxMappingDepthException`:** `VeloxMappingException` türevi; `SourceType` ve `DestinationType` özellikleri eşlemenin kesildiği tür çiftini verir. Bkz. [İstisnalar](./api/exceptions.md#veloxmappingdepthexception).
- **`cfg.MaxMappingDepth`:** İsteğe bağlı genel derinlik sınırı (varsayılan `0`, kapalı). Aşıldığında veri kırpılmaz, `VeloxMappingDepthException` fırlatılır. Etkin değer `MapperConfiguration.MaxMappingDepth` ile okunur. Bkz. [Döngüsel Referanslar](./circular-references.md#çok-derin-grafikler).

### Düzeltilenler

- **`MaxDepth` ve polimorfik eşlemeler (davranış değişikliği):** `Include` / `IncludeBase` / `IncludeAllDerived` yolunda her kat iki kez sayılıyordu (taban ve türetilmiş eşleme ayrı ayrı); `MaxDepth(3)` yalnızca 1 kat eşliyordu. Artık her kat bir kez sayılır ve `MaxDepth(n)` tam `n` kat eşler. `MaxDepth` ile `Include` kullanan eşlemelerde eskisinden daha fazla kat eşlenir; değeri gözden geçirin.
- **`MaxDepth` ve sözlük kaynakları:** `CreateMap<Dictionary<string, object>, T>().MaxDepth(n)` ve `ExpandoObject` kaynaklı eşlemelerde sınır uygulanmıyordu; artık uygulanır.
- **`MaxDepth` ve `ConvertUsing`:** Dönüştürücü tanımlı bir eşlemede `MaxDepth` sayılmıyordu; içinden `context.Mapper.Map` çağıran dönüştürücülerde sınır etkisizdi. Artık sayılır.

### Yükseltme

Paket sürümünü 6.2.0'a güncelleyin. Güvenilmeyen girdi eşleyen uç noktalarda `VeloxMappingDepthException` için bir `catch` eklemeniz ve `cfg.MaxMappingDepth` tanımlamanız önerilir.

## 6.1.0 — 2026-11-05

AutoMapper paritesini tamamlayan ve geçiş betiğini sağlamlaştıran sürüm. Kırıcı değişiklik yoktur; 6.0.0'dan paket sürümünü güncelleyerek geçilir.

### Eklenenler

- **`IMapperBase` arayüzü:** `IMapper` artık AutoMapper'daki gibi `IMapperBase`'den türer; `IMapperBase` parametresi alan kod derlenir.
- **Nesneden sözlüğe eşleme:** Bir nesne `Dictionary<string, object>`, `IDictionary<string, object>`, `IDictionary` veya `ExpandoObject` hedefine yapılandırma gerekmeden eşlenir; `ExpandoObject` kaynaklar sözlük olarak okunur (AutoMapper ile aynı). Bkz. [Sözlük Eşleme](./dictionary-mapping.md).
- **`IRuntimeMapper` arayüzü:** `ResolutionContext.Mapper` artık AutoMapper ile aynı şekilde `IRuntimeMapper` türündedir (`IMapper`'dan türer). `IRuntimeMapper` kullanan resolver ve action kodu değiştirilmeden derlenir.
- **Geçiş betiği:** `*.razor` / `*.cshtml` dosyalarında `@using` ve `@inject` satırları güncellenir; `using AM = AutoMapper;` takma adları, `AutoMapper.AutoMapperMappingException` gibi tam nitelikli istisna adları ve `PrivateAssets` gibi ek nitelik içeren paket referansları dönüştürülür; yalnızca `AutoMapper.Extensions.Microsoft.DependencyInjection` paketine referans veren projelere `VeloxMapper` referansı eklenir; statik `Mapper.Initialize`/`Mapper.Map`, `AddCollectionMappers`, `AutoMapper.Internal` ve VB/F# dosyaları için gözden geçirme uyarıları eklendi. Çıkış kodu `1` yazılamayan dosya olduğunu bildirir.

### Düzeltilenler

- **İç içe `context.Mapper.Map(...)` çağrıları:** Resolver, converter veya action içinden başlatılan eşleme dış çağrının `Items`, `State`, `ConstructServicesUsing` fabrikası ve `PreserveReferences` önbelleğini devralır (AutoMapper davranışı). Önceki sürümde iç çağrı boş bir bağlamla başlıyordu.
- **Varsayılan `Get` ön eki:** AutoMapper'daki gibi `GetName` adlı kaynak **property**'leri de `Name` hedef üyesine eşlenir (daha önce yalnızca `GetName()` metotları tanınıyordu).
- **`null` string → `Nullable<enum>`:** Kaynak `null` ise hedef `null` kalır; önceki sürümde enum'un varsayılan değeri (0) atanıyordu. Aynı düzeltme tüm referans türü → `Nullable<T>` dönüşümleri için geçerlidir.
- **`IncludeMembers` + `ReverseMap`:** `IncludeMembers(s => s.Alt)` tanımı ters yönde `ForPath(s => s.Alt, o => o.MapFrom(d => d))` olarak uygulanır (AutoMapper davranışı); daha önce ters eşlemede alt nesne `null` kalıyordu.
- **DI kapsamı sızıntısı:** Kapsamlı (scoped) servis sağlayıcıya bağlı mapper'ların bağlam nesneleri artık iş parçacığı havuzunda tutulmaz; kapanmış DI kapsamları (ör. `DbContext`) gereksiz yere canlı kalmaz.
- **Geçiş betiği:** String sabitleri ve yorumlar içindeki `AutoMapper` metinleri artık değiştirilmez; `My.Legacy.AutoMapper.X` gibi kullanıcı namespace'leri dokunulmaz; UTF-8/UTF-16 dışındaki kodlamalar bozulmaz (dosya atlanır ve raporlanır); salt okunur bir dosya çalışmayı yarıda kesmez; kaynak kod içeren `packages` klasörleri taranır.
- **NuGet paketi:** 6.0.0 paketindeki derleme çıktıları geliştiricinin yerel klasör yolunu içeriyordu; paket artık deterministik derlenir (`/_/` yol maskesi).

## 6.0.0 — 2026-10-05

Bu sürümün ana hedefi AutoMapper ile kaynak düzeyinde uyumluluktur: AutoMapper kullanan bir proje, paket ve `using` satırları değiştirilerek VeloxMapper ile derlenir. AutoMapper 13.0.1 ile yazılmış bir örnek uygulama, [geçiş betiği](./migration-script.md) çalıştırıldıktan sonra başka değişiklik yapılmadan derlendi ve aynı çıktıları üretti.

### Eklenenler

- **AutoMapper tür adları:** `IMapper`, `Mapper`, `Profile`, `ResolutionContext`, `IMappingOperationOptions`, `IValueResolver`, `IMemberValueResolver`, `IValueConverter`, `ITypeConverter`, `IMappingAction`, `IConfigurationProvider`, `MapperConfigurationExpression`, `TypeMap`, `PropertyMap` AutoMapper'daki adları ve imzalarıyla kullanılabilir. Tam liste: [API Eşleme Tablosu](./api-mapping.md).
- **`VeloxMapper.QueryableExtensions` namespace'i:** `ProjectTo` genişletme metotları AutoMapper ile aynı imzalarla bu namespace'tedir. `query.ProjectTo<T>(IMapper)` kısayolu eklendi.
- **`VeloxMapper.Configuration.Annotations` namespace'i:** `[Ignore]`, `[SourceMember]`, `[NullSubstitute]`, `[ValueResolver]`, `[ValueConverter]`, `[UseExistingValue]`, `[MappingOrder]`, `[MapAtRuntime]` öznitelikleri.
- **`[AutoMap]` özniteliği:** Hedef tür üzerinde `[AutoMap(typeof(Kaynak))]` ile eşleme tanımlama; `AddMaps` ve `AddVeloxMapper` taramasında kaydedilir.
- **`AddAutoMapper` takma adı:** `AddVeloxMapper` overload'larının tamamı `AddAutoMapper` adıyla da derlenir. `AddVeloxMapper((sp, cfg) => ...)` overload'u ve birden fazla çağrının tek yapılandırmada birleşmesi eklendi.
- **Yerleşik enum eşleme eklentisi:** `ConvertUsingEnumMapping(o => o.MapByName().MapValue(...))`; `AutoMapper.Extensions.EnumMapping` paketine gerek yoktur.
- **AutoMapper 15 imzaları:** `new MapperConfiguration(cfg => ..., ILoggerFactory)` ve `cfg.LicenseKey` (kabul edilir, yok sayılır).
- **Loglama:** `ILoggerFactory` verildiğinde (DI'da otomatik) teşhis olayları `VeloxMapper` kategorisine yazılır.
- **`MapFrom` ile farklı tür:** `MapFrom(s => s.Customer)` ifadesinin türü hedef üyeden farklı olabilir (`Customer` → `CustomerDto`, `List<OrderLine>` → `List<OrderLineDto>`); dönüşüm otomatik eşlenir.
- **Profil düzeyinde konvansiyonlar:** İsimlendirme kuralları, ön ekler, null ayarları ve `ShouldMap*` ayarları profil bazında verilebilir; profilde verilmeyen ayarlar global değerden gelir.
- **Geçiş betiği:** `tools/migrate-from-automapper.ps1`. Bkz. [Otomatik Geçiş Betiği](./migration-script.md).

### Değişenler (kırıcı)

| Değişiklik | 5.x | 6.0 |
| --- | --- | --- |
| `Map(source, destination)` dönüş değeri | `void` | Hedef nesneyi döndürür; iç nesneler ve koleksiyon örnekleri yerinde güncellenir |
| `Map` seçenek parametresi | `Action<VeloxResolutionContext>` | `Action<IMappingOperationOptions<...>>` |
| `ReverseMap()` dönüş değeri | İleri yönlü ifade | Ters yönlü ifade (zincirlenen kurallar ters yöne uygulanır) |
| `ReverseMap()` ve `Ignore` | Ignore kuralları ters çevrilirdi | Ignore kuralları ters çevrilmez |
| `DoNotValidate()` | Üyeyi yok sayardı | Yalnızca doğrulamadan muaf tutar; üye konvansiyonla eşlenmeye devam eder |
| `DisableCtorValidation()` | — | Yalnızca kurucu doğrulamasını kapatır |
| `ForAllMembers` parametresi | — | `IMemberConfigurationExpression<TSource, TDestination, object>` |
| Tek parametreli `ConvertUsing` | `Func<TSource?, TDestination>` | `Expression<Func<TSource, TDestination>>` (ProjectTo'da da çalışır) |
| `ValueTransformers.Add<T>` | `Func<T, T>` | `Expression<Func<T, T>>` |
| `MapFrom<TResolver>()` | Tür kısıtları vardı | Kısıt yok; `IValueResolver` veya `IVeloxValueResolver` uygulaması yapılandırmada doğrulanır |
| `MapperConfiguration`, `VeloxMapperOptions` | `VeloxMapper.Configuration` | `VeloxMapper` |
| DI uzantıları | `VeloxMapper.DependencyInjection` | `Microsoft.Extensions.DependencyInjection` |
| `ProjectTo` | `VeloxMapper.Extensions` | `VeloxMapper.QueryableExtensions` |
| DI kaydı | `IVeloxMapper` singleton | `IMapper` ve `IVeloxMapper` transient (derlenmiş kod `MapperConfiguration` üzerinde paylaşılır) |
| `ShouldMapField` varsayılanı | — | Public field'lar eşlenir (AutoMapper ile aynı) |
| `AddGlobalIgnore` | Tam ad | Ön ek eşleşmesi (`"Audit"` → `AuditTrail` de yok sayılır) |
| `Mapper.GetUnproxiedType` | Adı `Proxy` ile biten türleri de çözerdi | Yalnızca `Castle.Proxies` ve `System.Data.Entity.DynamicProxies` namespace'lerindeki türleri çözer |

### 5.x'ten yükseltme

1. Paket sürümünü güncelleyin:

   ```bash
   dotnet add package VeloxMapper --version 6.0.0
   ```

2. `using VeloxMapper.DependencyInjection;` satırlarını silin. `AddVeloxMapper` artık `Microsoft.Extensions.DependencyInjection` namespace'indedir.
3. `ProjectTo` kullanan dosyalara `using VeloxMapper.QueryableExtensions;` ekleyin. Eski `VeloxMapper.Extensions.QueryableExtensions.ProjectTo(IVeloxMapper)` metodu gizli olarak korunur ancak yeni kodda kullanmayın.
4. `using VeloxMapper.Configuration;` satırını yalnızca `MapperConfiguration` veya `VeloxMapperOptions` için kullanıyorsanız `using VeloxMapper;` ile değiştirin; bu türler artık `VeloxMapper` namespace'indedir.
5. Derleyin ve hataları düzeltin:
   - **Blok gövdeli `ConvertUsing(s => { ... })`:** İfade gövdeli bir lambdaya çevirin veya `ConvertUsing((s, d) => { ... })` overload'unu kullanın.
   - **Blok gövdeli `ValueTransformers.Add<T>(v => { ... })`:** İfade gövdeli lambdaya çevirin.
   - **`Map` seçenek lambdaları:** `opt => opt.Items["key"] = value` biçimi aynen derlenir. `VeloxResolutionContext`'e özgü başka üyeler kullanıyorsanız `IMappingOperationOptions` üyelerine (`Items`, `State`, `BeforeMap`, `AfterMap`, `ConstructServicesUsing`) çevirin.
6. Davranış değişikliklerini gözden geçirin:
   - `DoNotValidate()` ile bir üyenin **atanmamasını** bekliyorsanız `Ignore()` kullanın.
   - `ReverseMap()` öncesinde tanımlanan `Ignore` kurallarının ters yönde de geçerli olmasını bekliyorsanız ters yöne ayrıca `Ignore` ekleyin. `ReverseMap()` artık ters ifadeyi döndürdüğü için sonrasına zincirlediğiniz kuralların ters yöne uygulandığını kontrol edin.
   - Public field içeren türlerde field'lar artık eşlenir. İstemiyorsanız `cfg.ShouldMapField = f => false;` ayarlayın.
   - `AddGlobalIgnore("X")` artık `X` ile başlayan tüm üyeleri yok sayar.
   - `IMapper` örneğini singleton olarak saklayan kodunuz varsa kaldırın; `IMapper`'ı enjekte edin.
7. `AssertConfigurationIsValid()` testlerinizi ve tüm test paketinizi çalıştırın.

### Düzeltilenler

- `ProjectTo` ifadelerinde string birleştirme ve metot çağrıları artık reddedilmiyor.
- Enum → enum eşlemesi ada göre yapılıyor (bulunamazsa sayısal değere göre); AutoMapper ile aynı.
- `IncludeBase` ile birleştirilen eşlemelerde `ConstructUsing`, tür dönüştürücü ve `IncludeMembers` tanımlarının kaybolması düzeltildi.
- `ForPath` ile tanımlanan fonksiyon tabanlı `MapFrom` kuralları çalışıyor.
- Döngüsel nesne grafiklerinde `StackOverflowException` oluşmuyor; döngüsel tür grafiklerinde `PreserveReferences` otomatik etkinleşir.
- `ForMember` ile field hedef üyeleri yapılandırılabiliyor.
- `IVeloxMapper` singleton kaydedildiği için resolver'lara scoped bağımlılık enjekte edilememesi sorunu giderildi.
- Adı `Proxy` ile biten normal sınıfların yanlışlıkla proxy olarak çözülmesi düzeltildi.

## 5.2.0 — 2026-07-07

### Kaldırılanlar

- Benchmark projesi (`VeloxMapper.Benchmarks`), ASP.NET Core örnek projesi (`VeloxMapper.WebSample`) ve konsol demosu (`VeloxMapperDemo`) depodan kaldırıldı. Çözüm yalnızca çekirdek kütüphane, ana kütüphane, Source Generator ve birim testlerini içerir.
- Eski NuGet paket çıktıları temizlendi.

Kütüphane API'sinde değişiklik yoktur.

## 5.0.0 — 2026-05-29

### Eklenenler

- `As<T>()`: eşleme sonucunu türetilmiş bir türe yönlendirme.
- `SetMappingOrder()`: üyelerin eşlenme sırasını belirleme.
- `IncludeAllDerived()`: tanımlı tüm türetilmiş eşlemeleri polimorfik eşlemeye dahil etme.
- Open generic eşlemeler: `CreateMap(typeof(Source<>), typeof(Dest<>))`.
- `ConvertUsing(Func<...>)` lambda overload'u.
- `UseDestinationValue()`: iç nesne ve koleksiyonlarda mevcut hedef örneğini koruma.
- Source Generator, taban sınıflardaki public property'leri de tarar.

### Değişenler

- `VeloxMapper.Core` ve `VeloxMapper` paketleri tek bir `VeloxMapper` paketinde birleştirildi.

### Düzeltilenler

- `VeloxVersion.Current` sabitinin eski sürümü göstermesi düzeltildi.
- `ProjectTo` çağrılarındaki `Queryable` metot aramaları önbelleğe alındı.
- `ResolutionContext` gereksinimi kontrolü önbelleğe alındı.
- Yinelenen `ReferenceComparer` sınıfı tekilleştirildi.

## 4.1.2 ve öncesi

- `ForPath()`, `Include()`, `MaxDepth()`, `PreserveReferences()`.
- Temel dependency injection entegrasyonu (`AddVeloxMapper`).
- `IValueResolver`, `IMemberValueResolver` ve `IValueConverter` desteği.
