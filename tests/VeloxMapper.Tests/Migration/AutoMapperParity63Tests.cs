// 6.3.0 parite düzeltmeleri. Beklenen değerlerin tamamı AutoMapper 14.0.0 ile aynı girdiler koşturularak ölçülmüştür
// (iki kütüphaneyi yan yana çalıştıran örnek proje). Yorumlardaki kodlar (B1, D3, F2...) o projedeki satırlardır.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using VeloxMapper;
using VeloxMapper.Exceptions;
using VeloxMapper.QueryableExtensions;

namespace VeloxMapper.Tests.Migration.Parity63;

public class Company { public string Name { get; set; } = ""; }
public class Fee { public Company? Company { get; set; } public decimal Amount { get; set; } }
public class FeeDto { public string? CompanyName { get; set; } public decimal Amount { get; set; } }

public class User { public string Name { get; set; } = "u"; }
public class UserListDto { public string Name { get; set; } = ""; }
public class UserDto : UserListDto { public string? Extra { get; set; } }
public class Animal { public string Name { get; set; } = "a"; }
public class Dog : Animal { }
public class AnimalDto { public string Name { get; set; } = ""; }
public class DogDto : AnimalDto { }

public enum Status { None = 0, Open = 1, Done = 2 }
public class TaskItem { public Status Status { get; set; } public int Count { get; set; } public Guid Ref { get; set; } public string? Title { get; set; } }
public class Dep { public TaskItem? Task { get; set; } public List<int>? Nums { get; set; } }
public class DepDto
{
    public Status? TaskStatus { get; set; }
    public int? TaskCount { get; set; }
    public Guid? TaskRef { get; set; }
    public int PlainCount { get; set; }
    public string? TaskTitle { get; set; }
}

public class DepConventionDto { public Status? TaskStatus { get; set; } public int? TaskCount { get; set; } }
public class DepWideDto { public long? Wide { get; set; } public decimal? Dec { get; set; } public int? NumCount { get; set; } public int NumCountPlain { get; set; } }

public class LineDto { public string Sku { get; set; } = ""; }
public class Line { public string Sku { get; set; } = ""; }
public class OrderDto { public List<LineDto> Lines { get; set; } = new(); public LineDto? Main { get; set; } }
public class Order { public List<Line> Lines { get; set; } = new(); public Line? Main { get; set; } }

public class Owner { public string Name { get; set; } = ""; }
public class Item { public bool Active { get; set; } public Owner? Owner { get; set; } }
public class Basket { public string? Title { get; set; } public List<Item>? Items { get; set; } public Owner? A { get; set; } public Owner? B { get; set; } public TaskItem? Task { get; set; } }
public class OneDto<T> { public T Value { get; set; } = default!; }

public class CompanyNameResolver : IValueResolver<Fee, FeeDto, string?>
{
    public string? Resolve(Fee source, FeeDto destination, string? destMember, ResolutionContext context) => source.Company?.Name;
}

// ─── B: ReverseMap, düzleştirmenin tersi ────────────────────────────────────

public class ReverseFlatteningParityTests
{
    private static IMapper Custom() => new MapperConfiguration(c => c.CreateMap<Fee, FeeDto>()
        .ForMember(d => d.CompanyName, o => o.MapFrom(s => s.Company != null ? s.Company.Name : string.Empty)).ReverseMap()).CreateMapper();

    [Fact]
    public void B1_Ozel_MapFrom_olsa_da_ters_yonde_ic_nesne_kurulur()
        => Assert.Equal("X", Custom().Map<Fee>(new FeeDto { CompanyName = "X" }).Company?.Name);

    [Fact]
    public void B2_Ozel_MapFrom_olsa_da_mevcut_ic_nesnenin_alani_yazilir()
    {
        var existing = new Fee { Company = new Company { Name = "eski" } };
        var company = existing.Company;
        var result = Custom().Map(new FeeDto { CompanyName = "X" }, existing);
        Assert.Equal("X", result.Company?.Name);
        Assert.Same(company, result.Company);
    }

    [Fact]
    public void B3_B4_Yalniz_ad_kurali_bozulmadi()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Fee, FeeDto>().ReverseMap()).CreateMapper();
        Assert.Equal("X", mapper.Map<Fee>(new FeeDto { CompanyName = "X" }).Company?.Name);
        Assert.NotNull(mapper.Map<Fee>(new FeeDto { CompanyName = null }).Company);
    }

    [Fact]
    public void R1_Ileri_yonde_cozucu_sinifi_olsa_da_ters_cevrilir()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Fee, FeeDto>().ForMember(d => d.CompanyName, o => o.MapFrom<CompanyNameResolver>()).ReverseMap()).CreateMapper();
        Assert.Equal("X", mapper.Map<Fee>(new FeeDto { CompanyName = "X" }).Company?.Name);
    }

    [Fact]
    public void R3_Ileri_yonde_fonksiyon_MapFrom_olsa_da_ters_cevrilir()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Fee, FeeDto>().ForMember(d => d.CompanyName, o => o.MapFrom((s, d) => s.Company?.Name)).ReverseMap()).CreateMapper();
        Assert.Equal("X", mapper.Map<Fee>(new FeeDto { CompanyName = "X" }).Company?.Name);
    }

    [Fact]
    public void R4_R5_Ileri_yonde_sabit_MapFrom_olsa_da_ters_cevrilir()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Fee, FeeDto>().ForMember(d => d.CompanyName, o => o.MapFrom(s => "sabit")).ReverseMap()).CreateMapper();
        Assert.Equal("X", mapper.Map<Fee>(new FeeDto { CompanyName = "X" }).Company?.Name);
        Assert.NotNull(mapper.Map<Fee>(new FeeDto { CompanyName = null }).Company);
    }

    [Fact]
    public void R2_Ileri_yonde_Ignore_ters_cevrilmez()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Fee, FeeDto>().ForMember(d => d.CompanyName, o => o.Ignore()).ReverseMap()).CreateMapper();
        Assert.Null(mapper.Map<Fee>(new FeeDto { CompanyName = "X" }).Company);
    }
}

// ─── C: Include / IncludeBase, kaynak tür aynı ──────────────────────────────

public class SameSourceIncludeParityTests
{
    private static IMapper IncludeBaseMapper() => new MapperConfiguration(c =>
    {
        c.CreateMap<User, UserListDto>();
        c.CreateMap<User, UserDto>().IncludeBase<User, UserListDto>();
    }).CreateMapper();

    [Fact]
    public void C1_Kaynak_tur_ayniysa_taban_hedef_turu_doner()
    {
        Assert.Equal(typeof(UserListDto), IncludeBaseMapper().Map<UserListDto>(new User()).GetType());
        Assert.Equal(typeof(UserListDto), IncludeBaseMapper().Map<User, UserListDto>(new User()).GetType());
    }

    [Fact]
    public void C2_Koleksiyon_ogelerinde_de_taban_hedef_turu_doner()
        => Assert.Equal(typeof(UserListDto), IncludeBaseMapper().Map<List<UserListDto>>(new[] { new User() })[0].GetType());

    [Fact]
    public void C3_Turetilmis_hedef_istenirse_turetilmis_doner_ve_taban_kurallari_gecerli()
    {
        var dto = IncludeBaseMapper().Map<UserDto>(new User { Name = "ali" });
        Assert.Equal(typeof(UserDto), dto.GetType());
        Assert.Equal("ali", dto.Name);
    }

    [Fact]
    public void I1_Include_ile_de_kaynak_tur_ayniysa_yonlendirme_yapilmaz()
    {
        var mapper = new MapperConfiguration(c =>
        {
            c.CreateMap<User, UserListDto>().Include<User, UserDto>();
            c.CreateMap<User, UserDto>();
        }).CreateMapper();
        Assert.Equal(typeof(UserListDto), mapper.Map<UserListDto>(new User()).GetType());
    }

    [Fact]
    public void I2_I4_Kaynak_turetilmisse_yonlendirme_surer()
    {
        var mapper = new MapperConfiguration(c =>
        {
            c.CreateMap<Animal, AnimalDto>();
            c.CreateMap<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        }).CreateMapper();
        Assert.Equal(typeof(DogDto), mapper.Map<AnimalDto>(new Dog()).GetType());
        Assert.Equal(typeof(DogDto), mapper.Map<Animal, AnimalDto>(new Dog()).GetType());
        Assert.Equal(typeof(AnimalDto), mapper.Map<AnimalDto>(new Animal()).GetType());
    }

    [Fact]
    public void I5_I6_Karisik_tanimda_yalniz_daha_turetilmis_kaynak_yonlendirilir()
    {
        var mapper = new MapperConfiguration(c =>
        {
            c.CreateMap<Animal, AnimalDto>();
            c.CreateMap<Animal, DogDto>().IncludeBase<Animal, AnimalDto>();
            c.CreateMap<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        }).CreateMapper();
        Assert.Equal(typeof(AnimalDto), mapper.Map<AnimalDto>(new Animal()).GetType());
        Assert.Equal(typeof(DogDto), mapper.Map<AnimalDto>(new Dog()).GetType());
    }
}

// ─── D: üye zinciri, ara nesne null, hedef boş olabilen tür ─────────────────

public class NullableDestinationParityTests
{
    private static IMapper Mapper() => new MapperConfiguration(c => c.CreateMap<Dep, DepDto>()
        .ForMember(d => d.TaskStatus, o => o.MapFrom(s => s.Task!.Status))
        .ForMember(d => d.TaskCount, o => o.MapFrom(s => s.Task!.Count))
        .ForMember(d => d.TaskRef, o => o.MapFrom(s => s.Task!.Ref))
        .ForMember(d => d.PlainCount, o => o.MapFrom(s => s.Task!.Count))
        .ForMember(d => d.TaskTitle, o => o.MapFrom(s => s.Task!.Title))).CreateMapper();

    [Fact]
    public void D1_D2_D3_Ara_nesne_null_ise_bos_olabilen_hedef_null_kalir()
    {
        var dto = Mapper().Map<DepDto>(new Dep());
        Assert.Null(dto.TaskStatus);
        Assert.Null(dto.TaskCount);
        Assert.Null(dto.TaskRef);
    }

    [Fact]
    public void D4_D5_Bos_olamayan_hedef_varsayilan_deger_alir()
    {
        var dto = Mapper().Map<DepDto>(new Dep());
        Assert.Equal(0, dto.PlainCount);
        Assert.Null(dto.TaskTitle);
    }

    [Fact]
    public void D6_Ara_nesne_doluysa_deger_eslenir()
    {
        var dto = Mapper().Map<DepDto>(new Dep { Task = new TaskItem { Status = Status.Done, Count = 3, Ref = Guid.Parse("11111111-1111-1111-1111-111111111111"), Title = "t" } });
        Assert.Equal(Status.Done, dto.TaskStatus);
        Assert.Equal(3, dto.TaskCount);
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), dto.TaskRef);
        Assert.Equal(3, dto.PlainCount);
        Assert.Equal("t", dto.TaskTitle);
    }

    [Fact]
    public void D7_Mevcut_hedefteki_dolu_deger_null_olur()
    {
        var dto = Mapper().Map(new Dep(), new DepDto { TaskStatus = Status.Done, TaskCount = 5, TaskRef = Guid.NewGuid(), TaskTitle = "eski" });
        Assert.Null(dto.TaskStatus);
        Assert.Null(dto.TaskCount);
        Assert.Null(dto.TaskRef);
        Assert.Null(dto.TaskTitle);
    }

    [Fact]
    public void P08_P09_P13_Ad_kuraliyla_duzlesen_uyede_de_ayni()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Dep, DepConventionDto>()).CreateMapper();
        var dto = mapper.Map<DepConventionDto>(new Dep());
        Assert.Null(dto.TaskStatus);
        Assert.Null(dto.TaskCount);
        Assert.Null(mapper.Map(new Dep(), new DepConventionDto { TaskCount = 5 }).TaskCount);
        Assert.Equal(Status.Open, mapper.Map<DepConventionDto>(new Dep { Task = new TaskItem { Status = Status.Open } }).TaskStatus);
    }

    [Fact]
    public void P03_P04_P12_Yalniz_ayni_temel_turde_null_kalir_donusum_gerekiyorsa_varsayilan()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Dep, DepWideDto>()
            .ForMember(d => d.Wide, o => o.MapFrom(s => s.Task!.Count))
            .ForMember(d => d.Dec, o => o.MapFrom(s => s.Task!.Count))
            .ForMember(d => d.NumCount, o => o.MapFrom(s => s.Nums!.Count))
            .ForMember(d => d.NumCountPlain, o => o.MapFrom(s => s.Nums!.Count))).CreateMapper();
        var dto = mapper.Map<DepWideDto>(new Dep());
        Assert.Equal(0L, dto.Wide);      // int → long?: tür farklı, varsayılan 0
        Assert.Equal(0m, dto.Dec);       // int → decimal?: tür farklı, varsayılan 0
        Assert.Null(dto.NumCount);       // int → int?: null
        Assert.Equal(0, dto.NumCountPlain);
    }
}

// ─── F: MapFrom ifadelerinde null güvenliği ─────────────────────────────────

public class MapFromNullSafetyParityTests
{
    private static OneDto<T> Map<T>(System.Linq.Expressions.Expression<Func<Basket, T>> mapFrom, Basket source)
        => new MapperConfiguration(c => c.CreateMap<Basket, OneDto<T>>().ForMember(d => d.Value, o => o.MapFrom(mapFrom))).CreateMapper().Map<OneDto<T>>(source);

    private static Exception Inner(Action action)
    {
        var ex = Assert.Throws<VeloxMappingException>(action);
        Exception inner = ex;
        while (inner.InnerException != null) inner = inner.InnerException;
        return inner;
    }

    [Fact]
    public void F1_Null_koleksiyonda_Count_varsayilan_doner()
        => Assert.Equal(0, Map(s => s.Items!.Count(i => i.Active), new Basket()).Value);

    [Fact]
    public void F2_Null_koleksiyonda_Where_Select_bos_liste_doner()
    {
        var names = Map<List<string>>(s => s.Items!.Where(i => i.Active).Select(i => i.Owner!.Name).ToList(), new Basket()).Value;
        Assert.NotNull(names);
        Assert.Empty(names);

        var mapper = new MapperConfiguration(c => c.CreateMap<Basket, OneDto<List<string>>>()
            .ForMember(d => d.Value, o => o.MapFrom(s => s.Items!.Where(i => i.Active).Select(i => i.Owner!.Name)))).CreateMapper();
        Assert.Empty(mapper.Map<OneDto<List<string>>>(new Basket()).Value);
    }

    [Fact]
    public void F2_Zincirin_ortasindaki_null_da_varsayilan_doner()
        => Assert.Null(Map(s => s.Items!.OrderBy(i => i.Active).Select(i => i.Owner!.Name).FirstOrDefault(), new Basket()).Value);

    [Fact]
    public void F3_Ic_lambdadaki_null_nesne_AutoMapper_gibi_hata_verir()
    {
        var source = new Basket { Items = new() { new Item(), new Item() } };
        var inner = Inner(() => Map(s => s.Items!.OrderBy(i => i.Owner!.Name).Select(i => i.Owner!.Name).FirstOrDefault(), source));
        Assert.IsType<NullReferenceException>(inner);
    }

    [Fact]
    public void F4_Null_uzerinde_ornek_metodu_null_doner()
    {
        Assert.Null(Map(s => s.Title!.ToUpper(), new Basket()).Value);
        Assert.Null(Map(s => s.Title!.Substring(1), new Basket()).Value);              // P06
        Assert.Equal(0, Map(s => s.Title!.Trim().Length, new Basket()).Value);         // P05
        Assert.Equal("AB", Map(s => s.Title!.ToUpper(), new Basket { Title = "ab" }).Value);
    }

    [Fact]
    public void F4_Kaynaktan_baslamayan_ifadede_null_hatalari_varsayilana_doner()
    {
        Assert.Equal(0, Map(s => int.Parse(s.Title!), new Basket()).Value);                          // ArgumentNullException yutulur
        Assert.Null(Map(s => s.A!.Name + "-" + s.B!.Name, new Basket { B = new Owner { Name = "b" } }).Value);   // P01
        Assert.Null(Map(s => string.Concat(s.A!.Name, "x"), new Basket()).Value);                    // P07
        Assert.Equal(0, Map(s => s.Task!.Count + 1, new Basket()).Value);                            // P11
        Assert.Equal("a-b", Map(s => s.A!.Name + "-" + s.B!.Name, new Basket { A = new Owner { Name = "a" }, B = new Owner { Name = "b" } }).Value);
    }

    [Fact]
    public void F5_Baska_tur_hatalar_firlamaya_devam_eder()
        => Assert.IsType<FormatException>(Inner(() => Map(s => int.Parse(s.Title!), new Basket { Title = "x" })));

    [Fact]
    public void Kosullu_ifade_bozulmadi()
    {
        Assert.Equal(string.Empty, Map(s => s.A != null ? s.A.Name : string.Empty, new Basket()).Value);
        Assert.Equal("a", Map(s => s.A != null ? s.A.Name : string.Empty, new Basket { A = new Owner { Name = "a" } }).Value);
    }
}

// ─── E: tanımsız tür çifti ve katı kip ──────────────────────────────────────

public class MissingTypeMapParityTests
{
    private static IMapper Default() => new MapperConfiguration(c => c.CreateMap<OrderDto, Order>()).CreateMapper();

    private static MapperConfiguration StrictConfig(Action<VeloxMapperOptions>? extra = null) => new(c =>
    {
        c.CreateMissingTypeMaps = false;
        c.CreateMap<OrderDto, Order>();
        extra?.Invoke(c);
    });

    [Fact]
    public void Varsayilan_davranis_degismedi_tanimsiz_cift_kendiliginden_eslenir()
    {
        var config = new MapperConfiguration(c => c.CreateMap<OrderDto, Order>());
        Assert.True(config.CreateMissingTypeMaps);
        Assert.Equal("a", Default().Map<Order>(new OrderDto { Lines = { new LineDto { Sku = "a" } } }).Lines[0].Sku);
        Assert.Equal("a", Default().Map<Line>(new LineDto { Sku = "a" }).Sku);
        config.AssertConfigurationIsValid();
    }

    [Fact]
    public void E1_Kati_kipte_tanimsiz_ic_tur_hata_verir()
    {
        var mapper = StrictConfig().CreateMapper();
        var ex = Assert.Throws<VeloxMappingException>(() => mapper.Map<Order>(new OrderDto { Lines = { new LineDto { Sku = "a" } } }));
        Assert.Contains("LineDto", ex.Message);
        Assert.Contains("CreateMap", ex.Message);
        Assert.Throws<VeloxMappingException>(() => mapper.Map<Order>(new OrderDto { Main = new LineDto() }));
    }

    [Fact]
    public void E2_Kati_kipte_bos_liste_ve_null_ic_nesne_hata_vermez()
    {
        var order = StrictConfig().CreateMapper().Map<Order>(new OrderDto());
        Assert.Empty(order.Lines);
        Assert.Null(order.Main);
    }

    [Fact]
    public void E3_Kati_kipte_tanimsiz_kok_cift_hata_verir()
    {
        var mapper = StrictConfig().CreateMapper();
        Assert.Throws<VeloxMappingException>(() => mapper.Map<Line>(new LineDto { Sku = "a" }));
        Assert.Throws<VeloxMappingException>(() => mapper.Map<LineDto, Line>(new LineDto { Sku = "a" }));
        Assert.Throws<VeloxMappingException>(() => mapper.Map(new LineDto(), new Line()));
        Assert.Throws<VeloxMappingException>(() => mapper.Map<List<Line>>(new[] { new LineDto() }));
    }

    [Fact]
    public void Kati_kipte_tanimli_ciftler_ve_yerlesik_donusumler_calisir()
    {
        var mapper = StrictConfig(c => c.CreateMap<LineDto, Line>()).CreateMapper();
        Assert.Equal("a", mapper.Map<Order>(new OrderDto { Lines = { new LineDto { Sku = "a" } }, Main = new LineDto { Sku = "m" } }).Lines[0].Sku);
        Assert.Equal(new[] { 1, 2 }, mapper.Map<List<int>>(new[] { 1, 2 }));
        Assert.Equal("5", mapper.Map<string>(5));
        Assert.Equal(Status.Done, mapper.Map<Status>("Done"));
        var same = new Line { Sku = "s" };
        Assert.Same(same, mapper.Map<Line>(same));
        Assert.Equal("d", mapper.Map<Line>(new Dictionary<string, object> { ["Sku"] = "d" }).Sku);
        Assert.Equal("o", mapper.Map<Dictionary<string, object>>(new Line { Sku = "o" })["Sku"]);
    }

    [Fact]
    public void Kati_kipte_AssertConfigurationIsValid_ic_ice_tanimsiz_ciftleri_bildirir()
    {
        var ex = Assert.Throws<VeloxValidationException>(() => StrictConfig().AssertConfigurationIsValid());
        Assert.Contains("LineDto", ex.Message);
        Assert.Contains("Lines", ex.Message);
        Assert.Contains("Main", ex.Message);

        StrictConfig(c => c.CreateMap<LineDto, Line>()).AssertConfigurationIsValid();
    }
}

// ─── G ve H: ProjectTo (Sqlite) ─────────────────────────────────────────────

public class Person { public int Id { get; set; } public string? Picture { get; set; } public string Name { get; set; } = ""; }
public class PersonDto { public int Id { get; set; } public string? Picture { get; set; } public string? PictureUrl { get; set; } public string Name { get; set; } = ""; }
public class PictureResolver : IValueResolver<Person, PersonDto, string?>
{
    public string? Resolve(Person source, PersonDto destination, string? destMember, ResolutionContext context) => "https://x/" + source.Picture;
}

public enum WorkStatus { Open = 1, Cancelled = 6 }
public class Ticket { public int Id { get; set; } public string Code { get; set; } = ""; public ICollection<Work> Works { get; set; } = new HashSet<Work>(); }
public class Work { public int Id { get; set; } public bool IsActive { get; set; } public WorkStatus Status { get; set; } public int Progress { get; set; } public int? TicketId { get; set; } public Ticket? Ticket { get; set; } }
public class TicketDto { public int Id { get; set; } public string Code { get; set; } = ""; public double AverageProgress { get; set; } public int ActiveCount { get; set; } }
public class WorkDto { public int Id { get; set; } public TicketDto? Ticket { get; set; } }

public class ParityDb : DbContext
{
    public DbSet<Person> People => Set<Person>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Work> Works => Set<Work>();
    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlite("Data Source=:memory:");

    public static ParityDb Create()
    {
        var db = new ParityDb();
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        db.People.Add(new Person { Picture = "a.jpg", Name = "Ali" });
        var ticket = new Ticket { Code = "T1" };
        ticket.Works.Add(new Work { IsActive = true, Status = WorkStatus.Open, Progress = 40 });
        ticket.Works.Add(new Work { IsActive = true, Status = WorkStatus.Cancelled, Progress = 90 });
        db.Tickets.Add(ticket);
        db.Works.Add(new Work { IsActive = true, Status = WorkStatus.Open, Progress = 10 }); // talebi olmayan iş
        db.SaveChanges();
        return db;
    }
}

public class ProjectionParityTests
{
    private static MapperConfiguration PictureConfig(bool strict = false, bool sameName = true) => new(c =>
    {
        c.EnableNullPropagationForQueryMapping = false;
        if (strict) c.CreateMissingTypeMaps = false;
        var map = c.CreateMap<Person, PersonDto>();
        if (sameName) map.ForMember(d => d.Picture, o => o.MapFrom<PictureResolver>()).ForMember(d => d.PictureUrl, o => o.Ignore());
        else map.ForMember(d => d.PictureUrl, o => o.MapFrom<PictureResolver>());
    });

    [Fact]
    public void G1_Cozuculu_uyenin_ayni_adli_kaynak_alani_varsa_o_alan_yansitilir()
    {
        using var db = ParityDb.Create();
        Assert.Equal("a.jpg", db.People.ProjectTo<PersonDto>(PictureConfig()).Single().Picture);
        Assert.Equal("a.jpg", db.People.ProjectTo<PersonDto>(PictureConfig(strict: true)).Single().Picture);
    }

    [Fact]
    public void G1b_Bellekte_Map_cozucuyu_kullanmaya_devam_eder()
    {
        using var db = ParityDb.Create();
        Assert.Equal("https://x/a.jpg", PictureConfig().CreateMapper().Map<PersonDto>(db.People.Single()).Picture);
    }

    [Fact]
    public void G2_Ayni_adli_kaynak_alani_yoksa_varsayilan_kipte_uye_atlanir()
    {
        using var db = ParityDb.Create();
        var dto = db.People.ProjectTo<PersonDto>(PictureConfig(sameName: false)).Single();
        Assert.Null(dto.PictureUrl);
        Assert.Equal("a.jpg", dto.Picture);
    }

    [Fact]
    public void G2_Ayni_adli_kaynak_alani_yoksa_kati_kipte_hata_verir()
    {
        using var db = ParityDb.Create();
        var ex = Assert.Throws<VeloxProjectionException>(() => db.People.ProjectTo<PersonDto>(PictureConfig(strict: true, sameName: false)).Single());
        Assert.Contains("PictureUrl", ex.Message);
    }

    [Fact]
    public void Kati_kipte_projeksiyonda_tanimsiz_ic_ice_cift_hata_verir()
    {
        using var db = ParityDb.Create();
        var strict = new MapperConfiguration(c => { c.CreateMissingTypeMaps = false; c.CreateMap<Work, WorkDto>(); });
        var ex = Assert.Throws<VeloxProjectionException>(() => db.Works.ProjectTo<WorkDto>(strict).ToList());
        Assert.Contains("TicketDto", ex.Message);

        var relaxed = new MapperConfiguration(c => c.CreateMap<Work, WorkDto>());
        Assert.Equal(3, db.Works.ProjectTo<WorkDto>(relaxed).ToList().Count);
    }

    private static MapperConfiguration TicketConfig(bool? nullPropagation) => new(c =>
    {
        c.EnableNullPropagationForQueryMapping = nullPropagation;
        c.CreateMap<Work, WorkDto>();
        c.CreateMap<Ticket, TicketDto>()
            .ForMember(d => d.AverageProgress, o => o.MapFrom(s => (s.Works != null)
                ? s.Works.Where(w => w.IsActive && w.Status != WorkStatus.Cancelled).Select(w => (double?)w.Progress).Average() ?? 0
                : 0))
            .ForMember(d => d.ActiveCount, o => o.MapFrom(s => s.Works.Count(w => w.IsActive)));
    });

    private static string Describe(IEnumerable<WorkDto> works)
        => string.Join(";", works.Select(w => w.Ticket == null ? "null" : FormattableString.Invariant($"{w.Ticket.Code}/{w.Ticket.AverageProgress}/{w.Ticket.ActiveCount}")));

    [Theory]
    [InlineData(null)]   // kütüphane varsayılanı (açık)
    [InlineData(true)]
    [InlineData(false)]
    public void H_Ic_ice_projeksiyonda_koleksiyon_uzerindeki_MapFrom_sorguya_cevrilir(bool? nullPropagation)
    {
        using var db = ParityDb.Create();
        var works = db.Works.OrderBy(w => w.Id).ProjectTo<WorkDto>(TicketConfig(nullPropagation)).ToList();
        // AutoMapper 14 sonucu: talebi olmayan işte Ticket null; diğerlerinde ortalama 40, etkin iş sayısı 2.
        Assert.Equal("T1/40/2;T1/40/2;null", Describe(works.OrderBy(w => w.Ticket == null)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void H_Kok_projeksiyon_bozulmadi(bool? nullPropagation)
    {
        using var db = ParityDb.Create();
        var ticket = db.Tickets.ProjectTo<TicketDto>(TicketConfig(nullPropagation)).Single();
        Assert.Equal(40, ticket.AverageProgress);
        Assert.Equal(2, ticket.ActiveCount);
    }
}
