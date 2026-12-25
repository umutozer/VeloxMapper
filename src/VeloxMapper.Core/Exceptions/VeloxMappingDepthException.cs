using System;

namespace VeloxMapper.Exceptions;

/// <summary>
/// Eşlenen nesne grafiği güvenle işlenemeyecek kadar derin olduğunda fırlatılır.
/// </summary>
/// <remarks>
/// Çok derin iç içe veri (ör. dışarıdan gelen, binlerce kat iç içe bir nesne) özyinelemeli eşlemede iş parçacığının
/// yığınını tüketir. .NET'te yığın taşması yakalanamaz ve süreci sonlandırır; VeloxMapper bunun yerine yığın tükenmeden
/// önce eşlemeyi keser ve bu istisnayı fırlatır. İstisna yakalanabilir; mapper ve iş parçacığı kullanılmaya devam edebilir.
/// </remarks>
public class VeloxMappingDepthException : VeloxMappingException
{
    /// <summary>Belirtilen hata mesajı ve eşleme türleri ile yeni bir istisna oluşturur.</summary>
    /// <param name="message">Hatayı açıklayan mesaj.</param>
    /// <param name="sourceType">Eşleme kesildiği sırada işlenen kaynak tür.</param>
    /// <param name="destinationType">Eşleme kesildiği sırada işlenen hedef tür.</param>
    public VeloxMappingDepthException(string message, Type? sourceType, Type? destinationType) : base(message)
    {
        SourceType = sourceType;
        DestinationType = destinationType;
    }

    /// <summary>Eşleme kesildiği sırada işlenen kaynak tür.</summary>
    public Type? SourceType { get; }

    /// <summary>Eşleme kesildiği sırada işlenen hedef tür.</summary>
    public Type? DestinationType { get; }
}
