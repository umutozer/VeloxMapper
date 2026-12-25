---
title: "Döngüsel Referanslar"
description: "Kendine veya birbirine referans veren nesne grafiklerini StackOverflow olmadan eşleyin; derinliği MaxDepth ve MaxMappingDepth ile sınırlayın."
section: advanced
order: 70
---

# Döngüsel Referanslar

Ebeveyn–çocuk ilişkileri, ağaç yapıları ve EF Core navigation property'leri çoğu zaman döngüsel nesne grafikleri oluşturur. VeloxMapper bu grafikleri otomatik olarak algılar ve aynı kaynak nesneyi tekrar eşlemek yerine daha önce oluşturduğu hedef örneğini kullanır.

## Otomatik referans koruması

```csharp title="Models.cs"
public class Category
{
    public string Name { get; set; } = "";
    public Category? Parent { get; set; }
    public List<Category> Children { get; set; } = new();
}

public class CategoryDto
{
    public string Name { get; set; } = "";
    public CategoryDto? Parent { get; set; }
    public List<CategoryDto> Children { get; set; } = new();
}
```

```csharp
var config = new MapperConfiguration(cfg => cfg.CreateMap<Category, CategoryDto>());

var root = new Category { Name = "Elektronik" };
var child = new Category { Name = "Telefon", Parent = root };
root.Children.Add(child);

var dto = config.CreateMapper().Map<CategoryDto>(root);
// dto.Children[0].Parent, dto ile aynı örnektir; döngü yeniden eşlenmez.
```

> [!NOTE]
> Referans koruması **döngüleri** keser, **derinliği** kesmez. Döngü içermeyen ama çok derin bir zincir için [Çok derin grafikler](#çok-derin-grafikler) bölümüne bakın.

Yapılandırma oluşturulurken eşlemeler arasındaki tür ilişkileri incelenir. Bir eşleme, üyeleri aracılığıyla (doğrudan veya başka eşlemeler üzerinden) kendisine geri dönüyorsa o eşleme için `PreserveReferences` otomatik olarak açılır. `MaxDepth` tanımlı eşlemelerde otomatik açılmaz.

## PreserveReferences

Döngü algılaması yalnızca açık `CreateMap` tanımları arasında yapılır. Grafikte aynı nesneye birden çok yoldan ulaşılıyorsa ve hedefte de aynı örneğin paylaşılmasını istiyorsanız referans korumasını açıkça etkinleştirin:

```csharp
cfg.CreateMap<Employee, EmployeeDto>().PreserveReferences();
```

Referans koruması tek bir `Map` çağrısı içinde geçerlidir; kaynak nesne referans eşitliğiyle (`ReferenceEquals`) izlenir. Ayrı `Map` çağrıları arasında hedef örnekleri paylaşılmaz.

> [!NOTE]
> Referans koruması her eşlenen nesne için bir sözlük araması ekler. Döngü içermeyen büyük grafiklerde gereksiz yere açmayın.

## MaxDepth

`MaxDepth(n)` rekürsif bir eşlemenin en fazla kaç seviye derinliğe ineceğini sınırlar. Sınırın altındaki seviyeler hedefte `null` (veya varsayılan değer) olur:

```csharp
cfg.CreateMap<Category, CategoryDto>().MaxDepth(2);

var tree = new Category { Name = "1", Parent = new Category { Name = "2", Parent = new Category { Name = "3" } } };
var dto = mapper.Map<CategoryDto>(tree);
// dto.Name → "1", dto.Parent.Name → "2", dto.Parent.Parent → null
```

`MaxDepth` hem bellek içi eşlemede hem de [ProjectTo](./projection.md#rekürsif-modeller-ve-maxdepth) sorgularında çalışır. `ProjectTo` ile rekürsif bir model kullanıyorsanız `MaxDepth` zorunludur; tanımlanmazsa sorgu üretilirken `VeloxProjectionException` fırlatılır.

`MaxDepth(n)` her yolda aynı şekilde sayılır: düz üyeler, koleksiyonlar, kurucu parametreleri (konumsal `record`), polimorfik eşlemeler (`Include` / `IncludeBase` / `IncludeAllDerived`), `CreateMap` ile tanımlanmış sözlük ve `ExpandoObject` kaynakları, içinden `context.Mapper.Map` çağıran resolver, `ConvertUsing` ve `AfterMap` kodu.

> [!NOTE]
> 6.2.0 öncesinde `MaxDepth` polimorfik yolda her katı iki kez sayıyordu (grafik beklenenden erken kırpılıyordu), sözlük kaynaklarında ve `ConvertUsing` tanımlı eşlemelerde ise hiç uygulanmıyordu. Bkz. [Sürüm Notları](./changelog.md).

## Çok derin grafikler

Döngü içermeyen bir grafik de sorun çıkarabilir: zincirdeki her nesne farklıysa (binlerce kat iç içe bir kategori ağacı, dışarıdan gelen derin bir JSON gövdesi) referans koruması devreye girmez ve eşleme her kat için bir özyineleme adımı atar. .NET'te yığın taşması yakalanamaz; `try/catch` ile durdurulamaz ve bütün süreci sonlandırır. Eşleyiciye güvenilmeyen kaynaktan gelen veri ulaşıyorsa bu bir hizmet dışı bırakma açığıdır.

VeloxMapper 6.2.0 iki katmanlı koruma sağlar.

### Yığın koruması (her zaman açık)

Çalışma zamanındaki her iç içe eşleme adımında iş parçacığının kalan yığını denetlenir. Yığın tükenmek üzereyse eşleme kesilir ve yakalanabilir bir `VeloxMappingDepthException` fırlatılır:

```text
Eşleştirme durduruldu: nesne grafiği çok derin (Category -> CategoryDto). İç içe eşleme iş parçacığının yığınını tüketmek üzereydi; yığın taşmasıyla sürecin çökmesini önlemek için eşleme kesildi. ...
```

```csharp
try
{
    var dto = mapper.Map<CategoryDto>(untrustedInput);
}
catch (VeloxMappingDepthException)
{
    return Results.BadRequest("Gönderilen veri çok derin.");
}
```

Bu koruma yapılandırma gerektirmez, kapatılamaz ve daha önce çalışan hiçbir eşlemenin sonucunu değiştirmez; yalnızca süreci düşürecek bir eşlemeyi hataya çevirir. Sınır sabit bir kat sayısı değildir: iş parçacığının yığın boyutuna, çağrının yığında ne kadar derinden yapıldığına ve eşlenen türlere bağlıdır. İstisnadan sonra aynı mapper ve aynı iş parçacığı kullanılmaya devam edebilir.

Koruma şu yolların hepsinde çalışır: iç içe üyeler, koleksiyon öğeleri, polimorfik eşlemeler, arayüz türündeki üyeler, sözlük ve `ExpandoObject` kaynakları, kurucu parametreleri, mevcut hedefe eşleme, türsüz `Map(object, Type, Type)` çağrıları ve resolver / `ConvertUsing` / `BeforeMap` / `AfterMap` içinden yapılan `context.Mapper.Map` çağrıları.

### MaxMappingDepth (isteğe bağlı sınır)

Yığının dolmasını beklemeden, öngörülebilir bir katta hata almak için genel bir sınır tanımlayın:

```csharp
var config = new MapperConfiguration(cfg =>
{
    cfg.MaxMappingDepth = 64;
    cfg.CreateMap<Category, CategoryDto>();
});
```

Kök nesne 1. kattır. Sınır aşılırsa veri kırpılmaz; `VeloxMappingDepthException` fırlatılır:

```text
Eşleştirme durduruldu: nesne grafiği çok derin (Category -> CategoryDto). İç içe eşleme derinliği yapılandırılan MaxMappingDepth sınırını (64) aştı. ...
```

Varsayılan değer `0`'dır (sınır yok). Sayaç çalışma zamanındaki iç içe eşleme çağrılarını sayar:

- Kendine referans veren türlerde, koleksiyon öğelerinde, sözlük kaynaklarında ve `context.Mapper.Map` çağıran kullanıcı kodunda her kat bir sayılır.
- Polimorfik yönlendirme (taban eşlemeden türetilmiş eşlemeye geçiş) yeni bir kat sayılmaz.
- Üst ifadeye gömülen, kendine referans vermeyen sığ alt türler (en çok iki kat) ayrıca sayılmaz. Bu yüzden sınır, nesne derinliğinin tam karşılığı değil, bir üst sınırıdır; güvenlik sınırı olarak kullanın, iş kuralı olarak değil.
- Geniş ama sığ koleksiyonlar (binlerce öğeli bir liste) sınıra takılmaz.

`MaxDepth` ile farkı:

| | `MaxDepth(n)` | `cfg.MaxMappingDepth = n` |
| --- | --- | --- |
| Kapsam | Tek bir `CreateMap` | Bütün yapılandırma |
| Sınır aşılınca | Alt katlar `null` olur (sessiz) | `VeloxMappingDepthException` |
| Amaç | Grafiğin bilerek kırpılması | Beklenmeyen derinliğe karşı güvenlik sınırı |

İkisi birlikte kullanılabilir: `MaxDepth` daha küçükse grafik önce kırpılır ve istisna oluşmaz.

## Hangisini kullanmalı

| Senaryo | Öneri |
| --- | --- |
| Ebeveyn–çocuk, iki yönlü navigation property'ler | Varsayılan davranış yeterli |
| Paylaşılan alt nesneler (aynı adres birden çok kişide) | `PreserveReferences()` |
| Derin ağaçlarda yalnızca ilk birkaç seviye gerekiyor | `MaxDepth(n)` |
| `ProjectTo` ile rekürsif model | `MaxDepth(n)` (zorunlu) |
| Güvenilmeyen kaynaktan gelen veri (API girdisi, içe aktarılan dosya) | `cfg.MaxMappingDepth = n` ve `VeloxMappingDepthException` için `catch` |
| API yanıtında döngü istemiyorsanız (JSON serileştirme) | Döngüyü DTO tasarımında kırın: `ParentId` gibi tanımlayıcı kullanın |

Hedef nesnelerde döngü kalırsa `System.Text.Json` serileştirmesi varsayılan ayarlarla hata verir. DTO'larınızı döngü içermeyecek şekilde tasarlamak çoğu zaman en temiz çözümdür.

## AutoMapper uyumluluğu

`PreserveReferences` ve `MaxDepth` AutoMapper ile aynıdır. Döngüsel tür grafiklerinde `PreserveReferences`'ın otomatik açılması da AutoMapper davranışıyla aynıdır.

Çok derin grafiklerde davranış farklıdır: AutoMapper, güvenlik düzeltmesini içeren sürümlerinde kendine referans veren eşlemelere varsayılan bir derinlik sınırı uygular ve sınırın altını sessizce `null` bırakır. VeloxMapper veriyi kendiliğinden kırpmaz; `VeloxMappingDepthException` fırlatır. `MaxMappingDepth` ve `VeloxMappingDepthException` VeloxMapper'a özgüdür. Bkz. [Davranış Farkları](./behavior-differences.md#7-çok-derin-nesne-grafikleri).
