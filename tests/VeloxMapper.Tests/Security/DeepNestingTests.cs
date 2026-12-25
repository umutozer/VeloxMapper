using System.Dynamic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VeloxMapper.Exceptions;
using VeloxMapper.Generators;

namespace VeloxMapper.Tests.Security;

/// <summary>
/// Çok derin iç içe veri, süreci "Stack overflow" ile düşürmek yerine yakalanabilir bir <see cref="VeloxException"/>
/// türevine yol açmalıdır. Yığın taşması test sürecini öldürdüğü için derin eşlemeler küçük ve açık yığınlı ayrı
/// bir iş parçacığında koşulur; sonuç ya da istisna ana iş parçacığına taşınır.
/// </summary>
public class DeepNestingTests
{
    private const int SmallStack = 256 * 1024;
    private const int LargeStack = 64 * 1024 * 1024;
    private const int Deep = 50_000;

    // ─── Modeller ───────────────────────────────────────────────────────────

    public class Node { public string Name { get; set; } = ""; public Node? Child { get; set; } }
    public class NodeDto { public string Name { get; set; } = ""; public NodeDto? Child { get; set; } }

    public class Tree { public string Name { get; set; } = ""; public List<Tree> Children { get; set; } = new(); }
    public class TreeDto { public string Name { get; set; } = ""; public List<TreeDto> Children { get; set; } = new(); }

    public class PBase { public string Name { get; set; } = ""; public PBase? Child { get; set; } }
    public class PDerived : PBase { public int Extra { get; set; } }
    public class PBaseDto { public string Name { get; set; } = ""; public PBaseDto? Child { get; set; } }
    public class PDerivedDto : PBaseDto { public int Extra { get; set; } }

    public interface IItem { string Name { get; } IItem? Child { get; } }
    public class Item : IItem { public string Name { get; set; } = ""; public IItem? Child { get; set; } }
    public class ItemDto { public string Name { get; set; } = ""; public ItemDto? Child { get; set; } }

    public class Box { public string Name { get; set; } = ""; public object? Inner { get; set; } }
    public class BoxDto { public string Name { get; set; } = ""; public object? Inner { get; set; } }

    public class Rec { public string Name { get; set; } = ""; public Rec? Child { get; set; } }
    public record RecDto(string Name, RecDto? Child);

    public class Person { public string Name { get; set; } = ""; public Person? Parent { get; set; } public List<Person> Children { get; set; } = new(); }
    public class PersonDto { public string Name { get; set; } = ""; public PersonDto? Parent { get; set; } public List<PersonDto> Children { get; set; } = new(); }

    public class ChildViaMapperResolver : IValueResolver<Node, NodeDto, NodeDto?>
    {
        public NodeDto? Resolve(Node source, NodeDto destination, NodeDto? destMember, ResolutionContext context)
            => source.Child == null ? null : context.Mapper.Map<NodeDto>(source.Child);
    }

    // ─── Yardımcılar ────────────────────────────────────────────────────────

    /// <summary>Eylemi verilen yığın boyutuna sahip ayrı bir iş parçacığında koşar; atılan istisnayı döndürür.</summary>
    internal static Exception? RunOnThread(Action action, int stackSize = SmallStack)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { captured = ex; }
        }, stackSize);
        thread.Start();
        thread.Join();
        return captured;
    }

    internal static void AssertTooDeep(Action action)
    {
        var ex = RunOnThread(action);
        Assert.NotNull(ex);
        var velox = Assert.IsType<VeloxMappingDepthException>(ex);
        Assert.IsAssignableFrom<VeloxMappingException>(velox);
        Assert.NotNull(velox.SourceType);
        Assert.NotNull(velox.DestinationType);
        Assert.Contains("yığın", velox.Message);
        Assert.Contains("çok derin", velox.Message);
    }

    internal static Node Chain(int depth)
    {
        var root = new Node { Name = "0" };
        var current = root;
        for (var i = 1; i < depth; i++)
        {
            current.Child = new Node { Name = i.ToString() };
            current = current.Child;
        }

        return root;
    }

    internal static PBase PolyChain(int depth)
    {
        PBase root = new PDerived { Name = "0", Extra = 0 };
        var current = root;
        for (var i = 1; i < depth; i++)
        {
            current.Child = new PDerived { Name = i.ToString(), Extra = i };
            current = current.Child;
        }

        return root;
    }

    internal static Rec RecChain(int depth)
    {
        var root = new Rec { Name = "0" };
        var current = root;
        for (var i = 1; i < depth; i++)
        {
            current.Child = new Rec { Name = i.ToString() };
            current = current.Child;
        }

        return root;
    }

    internal static IDictionary<string, object> NestedDictionary(Func<IDictionary<string, object>> create, int depth)
    {
        var root = create();
        root["Name"] = "0";
        IDictionary<string, object> current = root;
        for (var i = 1; i < depth; i++)
        {
            var next = create();
            next["Name"] = i.ToString();
            current["Child"] = next;
            current = next;
        }

        return root;
    }

    internal static IDictionary<string, object> NewDictionary() => new Dictionary<string, object>();

    internal static IDictionary<string, object> NewExpando() => new ExpandoObject()!;

    internal static int Levels(NodeDto? dto)
    {
        var count = 0;
        for (; dto != null; dto = dto.Child) count++;
        return count;
    }

    internal static int Levels(Node? node)
    {
        var count = 0;
        for (; node != null; node = node.Child) count++;
        return count;
    }

    internal static int Levels(PBaseDto? dto)
    {
        var count = 0;
        for (; dto != null; dto = dto.Child) count++;
        return count;
    }

    internal static int Levels(RecDto? dto)
    {
        var count = 0;
        for (; dto != null; dto = dto.Child) count++;
        return count;
    }

    internal static IMapper NodeMapper() => new MapperConfiguration(cfg => cfg.CreateMap<Node, NodeDto>()).CreateMapper();

    internal static IMapper PolyMapper(string style, int maxDepth = 0) => new MapperConfiguration(cfg =>
    {
        switch (style)
        {
            case "Include":
            {
                var map = cfg.CreateMap<PBase, PBaseDto>().Include<PDerived, PDerivedDto>();
                if (maxDepth > 0) map.MaxDepth(maxDepth);
                cfg.CreateMap<PDerived, PDerivedDto>();
                break;
            }
            case "IncludeBase":
            {
                var map = cfg.CreateMap<PBase, PBaseDto>();
                if (maxDepth > 0) map.MaxDepth(maxDepth);
                cfg.CreateMap<PDerived, PDerivedDto>().IncludeBase<PBase, PBaseDto>();
                break;
            }
            default:
            {
                var map = cfg.CreateMap<PBase, PBaseDto>().IncludeAllDerived();
                if (maxDepth > 0) map.MaxDepth(maxDepth);
                cfg.CreateMap<PDerived, PDerivedDto>();
                break;
            }
        }
    }).CreateMapper();

    internal static IMapper ResolverMapper(int maxDepth = 0) => new MapperConfiguration(cfg =>
    {
        var map = cfg.CreateMap<Node, NodeDto>().ForMember(d => d.Child, o => o.MapFrom<ChildViaMapperResolver>());
        if (maxDepth > 0) map.MaxDepth(maxDepth);
    }).CreateMapper();

    internal static IMapper ConverterMapper(int maxDepth = 0) => new MapperConfiguration(cfg =>
    {
        var map = cfg.CreateMap<Node, NodeDto>();
        if (maxDepth > 0) map.MaxDepth(maxDepth);
        map.ConvertUsing((s, d, ctx) => new NodeDto { Name = s.Name, Child = s.Child == null ? null : ctx.Mapper.Map<NodeDto>(s.Child) });
    }).CreateMapper();

    internal static IMapper AfterMapMapper(int maxDepth = 0) => new MapperConfiguration(cfg =>
    {
        var map = cfg.CreateMap<Node, NodeDto>()
            .ForMember(d => d.Child, o => o.Ignore())
            .AfterMap((s, d, ctx) => d.Child = s.Child == null ? null : ctx.Mapper.Map<NodeDto>(s.Child));
        if (maxDepth > 0) map.MaxDepth(maxDepth);
    }).CreateMapper();

    internal static IMapper RecordMapper(int maxDepth = 0) => new MapperConfiguration(cfg =>
    {
        var map = cfg.CreateMap<Rec, RecDto>();
        if (maxDepth > 0) map.MaxDepth(maxDepth);
    }).CreateMapper();

    // ─── 1. Tek zincir ──────────────────────────────────────────────────────

    [Fact]
    public void Y01_Tek_zincir_Map_T_yakalanabilir_istisna_atar()
    {
        var mapper = NodeMapper();
        var root = Chain(Deep);
        AssertTooDeep(() => mapper.Map<NodeDto>(root));
    }

    [Fact]
    public void Y01_Tek_zincir_Map_TSource_TDestination_yakalanabilir_istisna_atar()
    {
        var mapper = NodeMapper();
        var root = Chain(Deep);
        AssertTooDeep(() => mapper.Map<Node, NodeDto>(root));
    }

    // ─── 2. Koleksiyon üzerinden derinlik ───────────────────────────────────

    [Fact]
    public void Y02_Koleksiyon_uzerinden_derinlik_yakalanabilir_istisna_atar()
    {
        var mapper = new MapperConfiguration(cfg => cfg.CreateMap<Tree, TreeDto>()).CreateMapper();
        var root = new Tree { Name = "0" };
        var current = root;
        for (var i = 1; i < Deep; i++)
        {
            var next = new Tree { Name = i.ToString() };
            current.Children.Add(next);
            current = next;
        }

        AssertTooDeep(() => mapper.Map<TreeDto>(root));
    }

    // ─── 3. Polimorfik eşleme ───────────────────────────────────────────────

    [Theory]
    [InlineData("Include")]
    [InlineData("IncludeBase")]
    [InlineData("IncludeAllDerived")]
    public void Y03_Polimorfik_esleme_yakalanabilir_istisna_atar(string style)
    {
        var mapper = PolyMapper(style);
        var root = PolyChain(Deep);
        AssertTooDeep(() => mapper.Map<PBase, PBaseDto>(root));
    }

    // ─── 4. Arayüz ve object türünde üye ────────────────────────────────────

    [Fact]
    public void Y04_Arayuz_turunde_uye_yakalanabilir_istisna_atar()
    {
        var mapper = new MapperConfiguration(cfg => cfg.CreateMap<IItem, ItemDto>()).CreateMapper();
        var root = new Item { Name = "0" };
        var current = root;
        for (var i = 1; i < Deep; i++)
        {
            var next = new Item { Name = i.ToString() };
            current.Child = next;
            current = next;
        }

        AssertTooDeep(() => mapper.Map<IItem, ItemDto>(root));
    }

    [Fact]
    public void Y04_Object_turunde_uye_referans_olarak_kopyalanir_ozyineleme_yok()
    {
        // object -> object üyesi eşlenmez, referans olarak atanır; bu yol derinlikten etkilenmez.
        var mapper = new MapperConfiguration(cfg => cfg.CreateMap<Box, BoxDto>()).CreateMapper();
        var root = new Box { Name = "0" };
        var current = root;
        for (var i = 1; i < Deep; i++)
        {
            var next = new Box { Name = i.ToString() };
            current.Inner = next;
            current = next;
        }

        BoxDto? dto = null;
        var ex = RunOnThread(() => dto = mapper.Map<BoxDto>(root));
        Assert.Null(ex);
        Assert.Same(root.Inner, dto!.Inner);
    }

    // ─── 5. Sözlük ve ExpandoObject kaynağı ─────────────────────────────────

    [Fact]
    public void Y05_Ic_ice_sozluk_kaynagi_yakalanabilir_istisna_atar()
    {
        var mapper = new MapperConfiguration(_ => { }).CreateMapper();
        var root = NestedDictionary(NewDictionary, Deep);
        AssertTooDeep(() => mapper.Map<Node>(root));
    }

    [Fact]
    public void Y05_Ic_ice_ExpandoObject_kaynagi_yakalanabilir_istisna_atar()
    {
        var mapper = new MapperConfiguration(_ => { }).CreateMapper();
        var root = NestedDictionary(NewExpando, Deep);
        AssertTooDeep(() => mapper.Map<Node>(root));
    }

    // ─── 6. Sözlük ve ExpandoObject hedefi ──────────────────────────────────

    [Fact]
    public void Y06_Nesneden_sozluge_ve_ExpandoObject_hedefine_ozyineleme_yok()
    {
        // Üye değerleri sözlüğe olduğu gibi (referansla) yazılır; iç içe nesne açılmaz, bu yol derinlikten etkilenmez.
        var mapper = new MapperConfiguration(_ => { }).CreateMapper();
        var root = Chain(Deep);
        Dictionary<string, object>? dictionary = null;
        IDictionary<string, object>? expando = null;
        var ex = RunOnThread(() =>
        {
            dictionary = mapper.Map<Dictionary<string, object>>(root);
            expando = mapper.Map<ExpandoObject>(root)!;
        });

        Assert.Null(ex);
        Assert.Same(root.Child, dictionary!["Child"]);
        Assert.Same(root.Child, expando!["Child"]);
    }

    // ─── 7. context.Mapper.Map çağıran kullanıcı kodu ───────────────────────

    [Fact]
    public void Y07_ConvertUsing_icinden_context_Mapper_Map_yakalanabilir_istisna_atar()
    {
        var mapper = ConverterMapper();
        var root = Chain(Deep);
        AssertTooDeep(() => mapper.Map<NodeDto>(root));
    }

    [Fact]
    public void Y07_ValueResolver_icinden_context_Mapper_Map_yakalanabilir_istisna_atar()
    {
        var mapper = ResolverMapper();
        var root = Chain(Deep);
        AssertTooDeep(() => mapper.Map<NodeDto>(root));
    }

    [Fact]
    public void Y07_AfterMap_icinden_context_Mapper_Map_yakalanabilir_istisna_atar()
    {
        var mapper = AfterMapMapper();
        var root = Chain(Deep);
        AssertTooDeep(() => mapper.Map<NodeDto>(root));
    }

    // ─── 8. Kurucu parametresi ──────────────────────────────────────────────

    [Fact]
    public void Y08_Konumsal_record_kurucu_parametresi_yakalanabilir_istisna_atar()
    {
        var mapper = RecordMapper();
        var root = RecChain(Deep);
        AssertTooDeep(() => mapper.Map<RecDto>(root));
    }

    // ─── 9. Mevcut hedefe eşleme ────────────────────────────────────────────

    [Fact]
    public void Y09_Mevcut_bos_hedefe_esleme_yakalanabilir_istisna_atar()
    {
        var mapper = NodeMapper();
        var root = Chain(Deep);
        AssertTooDeep(() => mapper.Map(root, new NodeDto()));
    }

    [Fact]
    public void Y09_Mevcut_derin_hedefe_esleme_yakalanabilir_istisna_atar()
    {
        var mapper = NodeMapper();
        var root = Chain(Deep);
        var destination = new NodeDto();
        var current = destination;
        for (var i = 1; i < Deep; i++)
        {
            current.Child = new NodeDto();
            current = current.Child;
        }

        AssertTooDeep(() => mapper.Map(root, destination));
    }

    // ─── 10. Türsüz çağrı ───────────────────────────────────────────────────

    [Fact]
    public void Y10_Tursuz_Map_cagrisi_yakalanabilir_istisna_atar()
    {
        var mapper = NodeMapper();
        var root = Chain(Deep);
        AssertTooDeep(() => mapper.Map(root, typeof(Node), typeof(NodeDto)));
        AssertTooDeep(() => mapper.Map(root, new NodeDto(), typeof(Node), typeof(NodeDto)));
    }

    // ─── 11. Source Generator ───────────────────────────────────────────────

    [Fact]
    public void Y11_Source_Generator_kendine_referans_veren_turde_ozyineleme_uretmez()
    {
        const string source = """
            #nullable enable
            using VeloxMapper.Attributes;
            [assembly: VeloxMap(typeof(Gen.GNode), typeof(Gen.GNodeDto))]
            namespace Gen
            {
                public class GNode { public string Name { get; set; } = ""; public GNode? Child { get; set; } public GNode? Same { get; set; } }
                public class GNodeDto { public string Name { get; set; } = ""; public GNodeDto? Child { get; set; } public GNode? Same { get; set; } }
            }
            """;

        var references = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(VeloxMapper.Attributes.VeloxMapAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location),
            MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("netstandard").Location),
        };
        var compilation = CSharpCompilation.Create("GenDeep", new[] { CSharpSyntaxTree.ParseText(source) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create(new MapperGenerator()).RunGenerators(compilation);
        var generated = string.Concat(driver.GetRunResult().GeneratedTrees.Select(t => t.ToString()));

        Assert.Contains("MapToGenGNodeDto", generated);
        // Farklı türdeki iç içe üye (Child) üretilen koda hiç girmez; aynı türdeki üye (Same) referansla atanır.
        Assert.DoesNotContain("Child", generated);
        Assert.Contains("Same = source.Same", generated);
        // Üretilen gövdede başka bir MapTo... çağrısı yoktur: özyineleme üretilmez.
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(generated, @"MapTo\w+\("));
    }

    // ─── 12. MaxDepth gerilemesi ────────────────────────────────────────────

    [Fact]
    public void G12_MaxDepth_duz_zincirde_eskisi_gibi_kirpar()
    {
        var mapper = new MapperConfiguration(cfg => cfg.CreateMap<Node, NodeDto>().MaxDepth(3)).CreateMapper();
        var dto = mapper.Map<NodeDto>(Chain(10));
        Assert.Equal(3, Levels(dto));
        Assert.Equal("2", dto.Child!.Child!.Name);
    }

    [Theory]
    [InlineData("Include")]
    [InlineData("IncludeBase")]
    [InlineData("IncludeAllDerived")]
    public void G12_MaxDepth_polimorfik_yolda_uygulanir(string style)
    {
        var mapper = PolyMapper(style, maxDepth: 3);
        var dto = mapper.Map<PBase, PBaseDto>(PolyChain(10));
        Assert.IsType<PDerivedDto>(dto);
        Assert.Equal(3, Levels(dto));
    }

    [Fact]
    public void G12_MaxDepth_ValueResolver_icinden_context_Mapper_Map_yolunda_uygulanir()
        => Assert.Equal(3, Levels(ResolverMapper(maxDepth: 3).Map<NodeDto>(Chain(10))));

    [Fact]
    public void G12_MaxDepth_AfterMap_icinden_context_Mapper_Map_yolunda_uygulanir()
        => Assert.Equal(3, Levels(AfterMapMapper(maxDepth: 3).Map<NodeDto>(Chain(10))));

    [Fact]
    public void G12_MaxDepth_ConvertUsing_icinden_context_Mapper_Map_yolunda_uygulanir()
        => Assert.Equal(3, Levels(ConverterMapper(maxDepth: 3).Map<NodeDto>(Chain(10))));

    [Fact]
    public void G12_MaxDepth_kurucu_parametresi_yolunda_uygulanir()
        => Assert.Equal(3, Levels(RecordMapper(maxDepth: 3).Map<RecDto>(RecChain(10))));

    [Fact]
    public void G12_MaxDepth_arayuz_turunde_uyede_uygulanir()
    {
        var mapper = new MapperConfiguration(cfg => cfg.CreateMap<IItem, ItemDto>().MaxDepth(3)).CreateMapper();
        var root = new Item { Name = "0", Child = new Item { Name = "1", Child = new Item { Name = "2", Child = new Item { Name = "3" } } } };
        var dto = mapper.Map<IItem, ItemDto>(root);
        Assert.Equal("2", dto.Child!.Child!.Name);
        Assert.Null(dto.Child.Child.Child);
    }

    [Fact]
    public void G12_MaxDepth_sozluk_ve_ExpandoObject_kaynaginda_uygulanir()
    {
        var mapper = new MapperConfiguration(cfg =>
        {
            cfg.CreateMap<Dictionary<string, object>, Node>().MaxDepth(3);
            cfg.CreateMap<ExpandoObject, Node>().MaxDepth(3);
        }).CreateMapper();

        Assert.Equal(3, Levels(mapper.Map<Node>(NestedDictionary(NewDictionary, 10))));
        Assert.Equal(3, Levels(mapper.Map<Node>(NestedDictionary(NewExpando, 10))));
    }

    // ─── 13. Döngüsel grafik ────────────────────────────────────────────────

    [Fact]
    public void G13_Dongusel_grafik_cokmeden_eslenir_ve_ayni_ornek_paylasilir()
    {
        var mapper = new MapperConfiguration(cfg => cfg.CreateMap<Person, PersonDto>()).CreateMapper();
        var parent = new Person { Name = "ebeveyn" };
        var child = new Person { Name = "çocuk", Parent = parent };
        parent.Children.Add(child);

        PersonDto? dto = null;
        var ex = RunOnThread(() => dto = mapper.Map<PersonDto>(parent));

        Assert.Null(ex);
        Assert.Equal("çocuk", dto!.Children.Single().Name);
        Assert.Same(dto, dto.Children.Single().Parent);
    }

    [Fact]
    public void G13_Kurucu_parametresinden_gecen_dongu_yakalanabilir_istisna_atar()
    {
        // Kurucu parametresi üzerinden kapanan gerçek bir döngü hiçbir zaman kurulamaz (nesne, kendi kurucusu
        // bitmeden önbelleğe giremez); süreç çökmesi yerine yakalanabilir istisna beklenir.
        var mapper = RecordMapper();
        var a = new Rec { Name = "a" };
        var b = new Rec { Name = "b", Child = a };
        a.Child = b;
        AssertTooDeep(() => mapper.Map<RecDto>(a));
    }

    // ─── 14. İstisnadan sonra mapper sağlıklı kalır ─────────────────────────

    [Fact]
    public void G14_Istisnadan_sonra_ayni_mapper_ayni_is_parcaciginda_dogru_esler()
    {
        var config = new MapperConfiguration(cfg =>
        {
            cfg.CreateMap<Node, NodeDto>();
            cfg.CreateMap<Person, PersonDto>();
        });
        var mapper = config.CreateMapper();
        var resolverMapper = ResolverMapper();
        var root = Chain(Deep);
        var parent = new Person { Name = "ebeveyn" };
        parent.Children.Add(new Person { Name = "çocuk", Parent = parent });

        Exception? first = null, second = null;
        NodeDto? small = null, viaResolver = null;
        PersonDto? person = null;
        var ex = RunOnThread(() =>
        {
            try { mapper.Map<NodeDto>(root); } catch (Exception e) { first = e; }
            try { resolverMapper.Map<NodeDto>(root); } catch (Exception e) { second = e; }

            small = mapper.Map<NodeDto>(Chain(5));
            person = mapper.Map<PersonDto>(parent);
            viaResolver = resolverMapper.Map<NodeDto>(Chain(5), opt => opt.Items["k"] = "v");
        });

        Assert.Null(ex);
        Assert.IsAssignableFrom<VeloxException>(first);
        Assert.IsAssignableFrom<VeloxException>(second);
        Assert.Equal(5, Levels(small));
        Assert.Equal("4", small!.Child!.Child!.Child!.Child!.Name);
        Assert.Same(person, person!.Children.Single().Parent);
        Assert.Equal(5, Levels(viaResolver));
    }

    // ─── 15. Koruma erken tetiklenmez ───────────────────────────────────────

    [Theory]
    [InlineData(1000)]
    [InlineData(20_000)]
    public void G15_Yeterli_yiginda_derin_zincir_eksiksiz_eslenir(int depth)
    {
        var mapper = NodeMapper();
        var resolverMapper = ResolverMapper();
        var root = Chain(depth);
        NodeDto? dto = null, viaResolver = null;
        var ex = RunOnThread(() =>
        {
            dto = mapper.Map<NodeDto>(root);
            viaResolver = resolverMapper.Map<NodeDto>(root);
        }, LargeStack);

        Assert.Null(ex);
        Assert.Equal(depth, Levels(dto));
        Assert.Equal(depth, Levels(viaResolver));
        var last = dto;
        while (last!.Child != null) last = last.Child;
        Assert.Equal((depth - 1).ToString(), last.Name);
    }

    [Fact]
    public void G15_Kucuk_yiginda_siradan_derinlik_eksiksiz_eslenir()
    {
        var mapper = NodeMapper();
        NodeDto? dto = null;
        var ex = RunOnThread(() => dto = mapper.Map<NodeDto>(Chain(64)));
        Assert.Null(ex);
        Assert.Equal(64, Levels(dto));
    }
}
