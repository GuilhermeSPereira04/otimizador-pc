using System.Runtime.InteropServices;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

/// <summary>
/// Perfil global do driver NVIDIA (DRS) via P/Invoke direto em nvapi64.dll (NvAPI_QueryInterface).
/// Sem a DLL (ou sem GPU NVIDIA) Disponivel é false e nada lança.
/// </summary>
public class NvidiaWindows : INvidia
{
    // IDs de função do NvAPI_QueryInterface (valores públicos do SDK).
    private const uint IdInitialize = 0x0150E828;
    private const uint IdCriarSessao = 0x0694D52E;
    private const uint IdDestruirSessao = 0xDAD9CFF8;
    private const uint IdCarregar = 0x375DBD6B;
    private const uint IdSalvar = 0xFCBC7E14;
    private const uint IdPerfilBase = 0xDA8466A0; // NvAPI_DRS_GetBaseProfile
    private const uint IdLerSetting = 0x73BF8338;
    private const uint IdGravarSetting = 0x577DD202;
    private const uint IdRestaurarSetting = 0x53F0381E;

    // NVDRS_SETTING_V1: version(4) nome(4096) id, tipo, local, isCurrentPredefined, isPredefinedValid (5x4) predef(4100) atual(4100)
    private const int TamanhoUniao = 4100;
    internal const int TamanhoSetting = 4 + 4096 + 5 * 4 + TamanhoUniao + TamanhoUniao; // 12320
    internal const uint VersaoSetting = TamanhoSetting | (1 << 16); // 0x13020
    private const int OffId = 4100, OffTipo = 4104, OffAtual = 4 + 4096 + 5 * 4 + TamanhoUniao; // 8220
    private const int SettingNaoEncontrado = -160;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate IntPtr QueryInterfaceFn(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int InitFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int SessaoFn(ref IntPtr sessao);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int SessaoSimplesFn(IntPtr sessao);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int PerfilFn(IntPtr sessao, ref IntPtr perfil);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int LerFn(IntPtr sessao, IntPtr perfil, uint id, IntPtr setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int GravarFn(IntPtr sessao, IntPtr perfil, IntPtr setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int RestaurarFn(IntPtr sessao, IntPtr perfil, uint id);

    private readonly ILog? _log;
    private readonly bool _disponivel;
    private readonly SessaoFn? _criar;
    private readonly SessaoSimplesFn? _destruir, _carregar, _salvar;
    private readonly PerfilFn? _perfilBase;
    private readonly LerFn? _ler;
    private readonly GravarFn? _gravar;
    private readonly RestaurarFn? _restaurar;

    public NvidiaWindows(ILog? log = null)
    {
        _log = log;
        try
        {
            if (!NativeLibrary.TryLoad("nvapi64.dll", out var lib)) return;
            if (!NativeLibrary.TryGetExport(lib, "nvapi_QueryInterface", out var qi)) return;
            var consulta = Marshal.GetDelegateForFunctionPointer<QueryInterfaceFn>(qi);

            T? Obter<T>(uint id) where T : Delegate
            {
                var p = consulta(id);
                return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(p);
            }

            var init = Obter<InitFn>(IdInitialize);
            _criar = Obter<SessaoFn>(IdCriarSessao);
            _destruir = Obter<SessaoSimplesFn>(IdDestruirSessao);
            _carregar = Obter<SessaoSimplesFn>(IdCarregar);
            _salvar = Obter<SessaoSimplesFn>(IdSalvar);
            _perfilBase = Obter<PerfilFn>(IdPerfilBase);
            _ler = Obter<LerFn>(IdLerSetting);
            _gravar = Obter<GravarFn>(IdGravarSetting);
            _restaurar = Obter<RestaurarFn>(IdRestaurarSetting);

            if (init is null || _criar is null || _destruir is null || _carregar is null || _salvar is null
                || _perfilBase is null || _ler is null || _gravar is null || _restaurar is null) return;
            _disponivel = init() == 0;
        }
        catch (Exception e)
        {
            _log?.Registrar($"NVAPI indisponível: {e.GetType().Name}: {e.Message}");
            _disponivel = false;
        }
    }

    public bool Disponivel => _disponivel;

    private T ComSessao<T>(Func<IntPtr, IntPtr, T> acao, bool salvar)
    {
        IntPtr sessao = IntPtr.Zero;
        Verificar(_criar!(ref sessao), "criar sessão");
        try
        {
            Verificar(_carregar!(sessao), "carregar configurações");
            IntPtr perfil = IntPtr.Zero;
            Verificar(_perfilBase!(sessao, ref perfil), "perfil base");
            var r = acao(sessao, perfil);
            if (salvar) Verificar(_salvar!(sessao), "salvar");
            return r;
        }
        finally { _destruir!(sessao); }
    }

    private static void Verificar(int status, string o)
    {
        if (status != 0) throw new InvalidOperationException($"NVAPI falhou ao {o} (status {status}).");
    }

    private static IntPtr NovoSetting(uint id)
    {
        var p = Marshal.AllocHGlobal(TamanhoSetting);
        for (var i = 0; i < TamanhoSetting; i += 4) Marshal.WriteInt32(p, i, 0);
        Marshal.WriteInt32(p, 0, unchecked((int)VersaoSetting)); // versão 1
        Marshal.WriteInt32(p, OffId, unchecked((int)id));
        return p;
    }

    public uint? LerGlobal(uint settingId)
    {
        if (!_disponivel) return null;
        try
        {
            return ComSessao<uint?>((s, perfil) =>
            {
                var set = NovoSetting(settingId);
                try
                {
                    var st = _ler!(s, perfil, settingId, set);
                    if (st == SettingNaoEncontrado) return null;
                    Verificar(st, "ler configuração");
                    return unchecked((uint)Marshal.ReadInt32(set, OffAtual));
                }
                finally { Marshal.FreeHGlobal(set); }
            }, false);
        }
        catch (Exception e)
        {
            // Só "não definido" vira null; falha de leitura sobe, para não virar falso conflito ou backup Original=null.
            _log?.Registrar($"NVAPI LerGlobal({settingId:X8}) falhou: {e.Message}");
            throw;
        }
    }

    public void GravarGlobal(uint settingId, uint valor)
    {
        if (!_disponivel) throw new InvalidOperationException("NVAPI indisponível.");
        ComSessao<int>((s, perfil) =>
        {
            var set = NovoSetting(settingId);
            try
            {
                Marshal.WriteInt32(set, OffTipo, 0); // NVDRS_DWORD_TYPE
                Marshal.WriteInt32(set, OffAtual, unchecked((int)valor));
                Verificar(_gravar!(s, perfil, set), "gravar configuração");
                return 0;
            }
            finally { Marshal.FreeHGlobal(set); }
        }, true);
    }

    public void RestaurarPadraoGlobal(uint settingId)
    {
        if (!_disponivel) throw new InvalidOperationException("NVAPI indisponível.");
        ComSessao<int>((s, perfil) =>
        {
            var st = _restaurar!(s, perfil, settingId);
            if (st != SettingNaoEncontrado) Verificar(st, "restaurar configuração");
            return 0;
        }, true);
    }
}
