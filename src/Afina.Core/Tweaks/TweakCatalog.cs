using Afina.Core.Platform;

namespace Afina.Core.Tweaks;

/// <summary>
/// Every tweak Afina offers. The list is short on purpose: only changes with a real reason
/// behind them, and none that weakens security or trips anti-cheat (FACEIT, Vanguard).
/// Order matters: the power plan comes before the plan settings, which change the active plan.
/// </summary>
public static class TweakCatalog
{
    public static IReadOnlyList<Tweak> Create(bool isLaptop) =>
    [
        // ---- Energia ----
        new PowerPlanTweak
        {
            Id = "power.plan",
            Title = "Plano de energia Alto desempenho",
            Description = "Mantém o processador pronto em vez de economizar energia. Num desktop o custo é só um pouco mais de consumo parado.",
            Category = TweakCategory.Energia,
            Evidence = Evidence.Situacional,
            Recommended = !isLaptop,
            Note = isLaptop ? "Em notebook gasta bateria: use só na tomada." : null,
            Scheme = PowerGuids.HighPerformance,
        },
        new PowerSettingTweak
        {
            Id = "power.usb",
            Title = "Não suspender USB",
            Description = "Impede o Windows de pôr mouse, teclado e headset USB para dormir. Evita travadinhas e reconexões.",
            Category = TweakCategory.Energia,
            Evidence = Evidence.Situacional,
            Recommended = true,
            Subgroup = PowerGuids.SubUsb,
            Setting = PowerGuids.UsbSelectiveSuspend,
            Desired = 0,
            Default = 1,
        },
        new PowerSettingTweak
        {
            Id = "power.pcie",
            Title = "PCIe sem economia de energia",
            Description = "Desliga a economia de energia do barramento da placa de vídeo e do SSD NVMe, que pode atrasar o link ao acordar.",
            Category = TweakCategory.Energia,
            Evidence = Evidence.Situacional,
            Recommended = true,
            Subgroup = PowerGuids.SubPciExpress,
            Setting = PowerGuids.PcieLinkStatePm,
            Desired = 0,
            Default = 1,
        },
        new PowerSettingTweak
        {
            Id = "power.parking",
            Title = "Todos os núcleos acordados",
            Description = "Desliga o core parking: nenhum núcleo do processador fica estacionado. No plano Alto desempenho já costuma vir assim.",
            Category = TweakCategory.Energia,
            Evidence = Evidence.Situacional,
            Recommended = !isLaptop,
            Subgroup = PowerGuids.SubProcessor,
            Setting = PowerGuids.CoreParkingMinCores,
            Desired = 100,
            Default = 100,
        },

        // ---- Gráficos ----
        new DirectXGlobalSettingTweak
        {
            Id = "gfx.windowed",
            Title = "Otimizações para jogos em janela",
            Description = "Jogos DirectX 10/11 em janela ou sem borda passam a usar o modo de apresentação moderno do Windows 11: latência de tela cheia.",
            Category = TweakCategory.Graficos,
            Evidence = Evidence.Comprovado,
            Recommended = true,
            Note = "Reabra o jogo para valer.",
            Setting = "SwapEffectUpgradeEnable",
            Desired = "1",
        },
        new RegistryTweak
        {
            Id = "gfx.dvr",
            Title = "Sem gravação em segundo plano",
            Description = "Desliga a gravação contínua da Xbox Game Bar, que fica codificando vídeo enquanto você joga.",
            Category = TweakCategory.Graficos,
            Evidence = Evidence.Comprovado,
            Recommended = true,
            Settings =
            [
                new(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegValue.DWord(0), RegValue.DWord(1)),
                new(RegHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", RegValue.DWord(0), null),
            ],
        },
        new RegistryTweak
        {
            Id = "gfx.gamemode",
            Title = "Modo de Jogo do Windows",
            Description = "Dá prioridade ao jogo aberto e segura atualizações durante a partida. Já vem ligado; aqui garantimos que está.",
            Category = TweakCategory.Graficos,
            Evidence = Evidence.EfeitoPequeno,
            Recommended = true,
            Settings =
            [
                new(RegHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", RegValue.DWord(1), null),
            ],
        },
        new RegistryTweak
        {
            Id = "gfx.hags",
            Title = "Agendamento de GPU por hardware",
            Description = "A placa de vídeo cuida da própria fila de trabalho. Neutro no FPS na maioria dos jogos; necessário para geração de quadros (DLSS 3, FSR 3).",
            Category = TweakCategory.Graficos,
            Evidence = Evidence.Situacional,
            RequiresRestart = true,
            Note = "Em alguns PCs piora a captura do OBS.",
            Settings =
            [
                new(RegHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", RegValue.DWord(2), null),
            ],
        },

        // ---- Entrada ----
        new MouseAccelerationTweak
        {
            Id = "input.accel",
            Title = "Sem aceleração do mouse",
            Description = "Desliga o \"Aumentar precisão do ponteiro\". A mira passa a depender só da distância que você move o mouse, não da velocidade.",
            Category = TweakCategory.Entrada,
            Evidence = Evidence.Comprovado,
            Recommended = true,
        },
        new AccessibilityHotkeysTweak
        {
            Id = "input.hotkeys",
            Title = "Sem atalhos de acessibilidade",
            Description = "Desliga os atalhos de Teclas de Aderência (Shift 5 vezes), Filtragem (Shift direito segurado) e Alternância, que abrem janelas no meio do jogo.",
            Category = TweakCategory.Entrada,
            Evidence = Evidence.Conforto,
            Recommended = true,
        },

        // ---- Sistema ----
        new RegistryTweak
        {
            Id = "sys.timer",
            Title = "Timer global de alta precisão",
            Description = "Faz o timer de 0,5 ms do Modo Jogo valer também para o jogo. Pode deixar o frametime mais estável em alguns jogos; noutros não muda nada.",
            Category = TweakCategory.Sistema,
            Evidence = Evidence.Situacional,
            RequiresRestart = true,
            Note = "Gasta um pouco mais de energia enquanto o Modo Jogo está ligado.",
            Settings =
            [
                new(RegHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", RegValue.DWord(1), null),
            ],
        },
        new RegistryTweak
        {
            Id = "sys.transparency",
            Title = "Sem transparência no Windows",
            Description = "Desliga o efeito de vidro das janelas e da barra de tarefas. Ganho mínimo com placa de vídeo dedicada.",
            Category = TweakCategory.Sistema,
            Evidence = Evidence.EfeitoPequeno,
            Settings =
            [
                new(RegHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", RegValue.DWord(0), RegValue.DWord(1)),
            ],
        },
    ];
}
