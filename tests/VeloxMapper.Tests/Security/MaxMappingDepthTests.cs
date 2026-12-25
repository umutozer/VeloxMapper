using System.Dynamic;
using VeloxMapper.Exceptions;
using static VeloxMapper.Tests.Security.DeepNestingTests;

namespace VeloxMapper.Tests.Security;

/// <summary>
/// <c>cfg.MaxMappingDepth</c>: yapılandırılabilir genel derinlik sınırı. Varsayılan kapalıdır; açıkken sınırı aşan
/// grafik sessizce kırpılmaz, <see cref="VeloxMappingDepthException"/> fırlatılır.
/// </summary>
public class MaxMappingDepthTests
{
    private const int Limit = 5;

    private static IMapper Limited(Action<VeloxMapperOptions> configure) => new MapperConfiguration(cfg =>
    {
        cfg.MaxMappingDepth = Limit;
        configure(cfg);
    }).CreateMapper();

    private static void AssertLimitExceeded(Action action)
    {
        var ex = Assert.Throws<VeloxMappingDepthException>(action);
        Assert.Contains("çok derin", ex.Message);
        Assert.Contains("MaxMappingDepth", ex.Message);
        Assert.Contains("(5)", ex.Message);
        Assert.NotNull(ex.SourceType);
        Assert.NotNull(ex.DestinationType);
    }

    private static Tree TreeChain(int depth)
    {
        var root = new Tree { Name = "0" };
        var current = root;
        for (var i = 1; i < depth; i++)
        {
            var next = new Tree { Name = i.ToString() };
            current.Children.Add(next);
            current = next;
        }

        return root;
    }

    private static int Levels(TreeDto? dto)
    {
        var count = 0;
        for (; dto != null; dto = dto.Children.Count > 0 ? dto.Children[0] : null) count++;
        return count;
    }

    [Fact]
    public void Varsayilan_kapalidir()
    {
        var config = new MapperConfiguration(cfg => cfg.CreateMap<Node, NodeDto>());
        Assert.Equal(0, config.MaxMappingDepth);
        Assert.Equal(500, DeepNestingTests.Levels(config.CreateMapper().Map<NodeDto>(Chain(500))));
    }

    [Fact]
    public void Negatif_deger_reddedilir()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new MapperConfiguration(cfg => cfg.MaxMappingDepth = -1));

    [Fact]
    public void Tek_zincir_sinira_kadar_eslenir_asinca_istisna_atar()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Node, NodeDto>());
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<NodeDto>(Chain(Limit))));
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<Node, NodeDto>(Chain(Limit))));
        AssertLimitExceeded(() => mapper.Map<NodeDto>(Chain(Limit + 1)));
        AssertLimitExceeded(() => mapper.Map<Node, NodeDto>(Chain(Limit + 1)));
        AssertLimitExceeded(() => mapper.Map(Chain(Limit + 1), typeof(Node), typeof(NodeDto)));
    }

    [Fact]
    public void Mevcut_hedefe_eslemede_uygulanir()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Node, NodeDto>());
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map(Chain(Limit), new NodeDto())));
        AssertLimitExceeded(() => mapper.Map(Chain(Limit + 1), new NodeDto()));
    }

    [Fact]
    public void Koleksiyon_uzerinden_derinlikte_uygulanir()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Tree, TreeDto>());
        Assert.Equal(Limit, Levels(mapper.Map<TreeDto>(TreeChain(Limit))));
        AssertLimitExceeded(() => mapper.Map<TreeDto>(TreeChain(Limit + 1)));
    }

    [Fact]
    public void Genis_ama_sig_koleksiyon_sinira_takilmaz()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Tree, TreeDto>());
        var root = new Tree { Name = "kök" };
        for (var i = 0; i < 1000; i++) root.Children.Add(new Tree { Name = i.ToString() });
        Assert.Equal(1000, mapper.Map<TreeDto>(root).Children.Count);
    }

    [Theory]
    [InlineData("Include")]
    [InlineData("IncludeBase")]
    [InlineData("IncludeAllDerived")]
    public void Polimorfik_yonlendirme_fazladan_kat_saymaz(string style)
    {
        var mapper = new MapperConfiguration(cfg =>
        {
            cfg.MaxMappingDepth = Limit;
            switch (style)
            {
                case "Include":
                    cfg.CreateMap<PBase, PBaseDto>().Include<PDerived, PDerivedDto>();
                    cfg.CreateMap<PDerived, PDerivedDto>();
                    break;
                case "IncludeBase":
                    cfg.CreateMap<PBase, PBaseDto>();
                    cfg.CreateMap<PDerived, PDerivedDto>().IncludeBase<PBase, PBaseDto>();
                    break;
                default:
                    cfg.CreateMap<PBase, PBaseDto>().IncludeAllDerived();
                    cfg.CreateMap<PDerived, PDerivedDto>();
                    break;
            }
        }).CreateMapper();

        var dto = mapper.Map<PBase, PBaseDto>(PolyChain(Limit));
        Assert.IsType<PDerivedDto>(dto);
        Assert.Equal(Limit, DeepNestingTests.Levels(dto));
        AssertLimitExceeded(() => mapper.Map<PBase, PBaseDto>(PolyChain(Limit + 1)));
    }

    [Fact]
    public void Sozluk_ve_ExpandoObject_kaynaginda_uygulanir()
    {
        var mapper = Limited(_ => { });
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<Node>(NestedDictionary(NewDictionary, Limit))));
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<Node>(NestedDictionary(NewExpando, Limit))));
        AssertLimitExceeded(() => mapper.Map<Node>(NestedDictionary(NewDictionary, Limit + 1)));
        AssertLimitExceeded(() => mapper.Map<Node>(NestedDictionary(NewExpando, Limit + 1)));
    }

    [Fact]
    public void ValueResolver_icinden_context_Mapper_Map_yolunda_uygulanir()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Node, NodeDto>().ForMember(d => d.Child, o => o.MapFrom<ChildViaMapperResolver>()));
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<NodeDto>(Chain(Limit))));
        AssertLimitExceeded(() => mapper.Map<NodeDto>(Chain(Limit + 1)));
    }

    [Fact]
    public void ConvertUsing_icinden_context_Mapper_Map_yolunda_uygulanir()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Node, NodeDto>()
            .ConvertUsing((s, d, ctx) => new NodeDto { Name = s.Name, Child = s.Child == null ? null : ctx.Mapper.Map<NodeDto>(s.Child) }));
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<NodeDto>(Chain(Limit))));
        AssertLimitExceeded(() => mapper.Map<NodeDto>(Chain(Limit + 1)));
    }

    [Fact]
    public void AfterMap_icinden_context_Mapper_Map_yolunda_uygulanir()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Node, NodeDto>()
            .ForMember(d => d.Child, o => o.Ignore())
            .AfterMap((s, d, ctx) => d.Child = s.Child == null ? null : ctx.Mapper.Map<NodeDto>(s.Child)));
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<NodeDto>(Chain(Limit))));
        AssertLimitExceeded(() => mapper.Map<NodeDto>(Chain(Limit + 1)));
    }

    [Fact]
    public void Kurucu_parametresi_yolunda_uygulanir()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Rec, RecDto>());
        Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<RecDto>(RecChain(Limit))));
        AssertLimitExceeded(() => mapper.Map<RecDto>(RecChain(Limit + 1)));
    }

    [Fact]
    public void MaxDepth_ile_birlikte_once_MaxDepth_kirpar_istisna_atilmaz()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Node, NodeDto>().MaxDepth(3));
        Assert.Equal(3, DeepNestingTests.Levels(mapper.Map<NodeDto>(Chain(50))));
    }

    [Fact]
    public void Dongusel_grafik_sinira_takilmaz()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Person, PersonDto>());
        var parent = new Person { Name = "ebeveyn" };
        parent.Children.Add(new Person { Name = "çocuk", Parent = parent });
        var dto = mapper.Map<PersonDto>(parent);
        Assert.Same(dto, dto.Children[0].Parent);
    }

    [Fact]
    public void Istisnadan_sonra_sayac_temizdir()
    {
        var mapper = Limited(cfg => cfg.CreateMap<Node, NodeDto>());
        var resolverMapper = Limited(cfg => cfg.CreateMap<Node, NodeDto>().ForMember(d => d.Child, o => o.MapFrom<ChildViaMapperResolver>()));
        for (var i = 0; i < 20; i++)
        {
            AssertLimitExceeded(() => mapper.Map<NodeDto>(Chain(Limit + 3)));
            AssertLimitExceeded(() => resolverMapper.Map<NodeDto>(Chain(Limit + 3)));
            Assert.Equal(Limit, DeepNestingTests.Levels(mapper.Map<NodeDto>(Chain(Limit))));
            Assert.Equal(Limit, DeepNestingTests.Levels(resolverMapper.Map<NodeDto>(Chain(Limit))));
        }
    }
}
