namespace Afina.App.ViewModels;

public sealed record Myth(string Title, string Promise, string Reality);

/// <summary>What boosters sell that Afina does not do, and why.</summary>
public sealed class MythsViewModel
{
    public IReadOnlyList<Myth> Myths { get; } =
    [
        new("Desligar o Isolamento de núcleo (VBS/HVCI)",
            "“Desliga a segurança e ganha FPS.”",
            "Em PCs atuais a perda é pequena, e o Vanguard (Valorant, LoL) e o FACEIT usam esses recursos para confiar no seu PC. Sem eles, você pode ficar sem jogar. O Afina nunca mexe nisso."),
        new("Desligar o Defender e o Windows Update",
            "“Serviços pesados roubando desempenho.”",
            "O Defender quase não pesa durante o jogo e o Update traz correções e drivers. Desligar deixa o PC aberto a vírus, que roubam muito mais desempenho (e contas)."),
        new("Desligar as proteções contra Spectre e Meltdown",
            "“Patches de segurança deixam a CPU lenta.”",
            "Em processadores recentes o custo em jogos é quase zero. Desligar deixa o PC vulnerável a ataques que funcionam até por uma página no navegador."),
        new("Limpador de memória RAM",
            "“Libera RAM para o jogo.”",
            "O Windows já entrega memória ao jogo quando ele pede. Forçar a limpeza joga fora dados em cache que logo voltam do disco, e isso causa travadinhas."),
        new("Limpador de registro",
            "“Registro sujo deixa o PC lento.”",
            "Entradas sobrando no registro não deixam nada lento. Apagar em massa já quebrou programas e o próprio Windows."),
        new("Desligar dezenas de serviços",
            "“Menos serviços, mais FPS.”",
            "Serviços parados quase não usam CPU. Desligar em massa quebra Wi-Fi, Bluetooth, impressora, Xbox app e atualizações, e o ganho medido é zero."),
        new("HPET, bcdedit e “timer” mágico",
            "“useplatformclock e disabledynamictick reduzem input lag.”",
            "Testes não mostram ganho, e forçar o HPET pode até piorar. O que funciona de verdade, o timer de 0,5 ms enquanto você joga, está no Modo Jogo e desliga sozinho."),
        new("Ajustes de rede (Nagle, TCPNoDelay, QoS)",
            "“Menos ping.”",
            "Jogos competitivos usam UDP e já cuidam disso no próprio código. Esses ajustes não mudam o ping; o que muda é cabo em vez de Wi-Fi e o servidor certo."),
        new("SystemResponsiveness e NetworkThrottlingIndex",
            "“Prioridade máxima para jogos.”",
            "Esses valores mexem no agendador de áudio e vídeo do Windows, não no jogo. Nos testes, efeito nenhum."),
        new("Apagar o cache de shaders",
            "“Limpa arquivos inúteis.”",
            "O cache existe para o jogo não recompilar shaders. Apagar causa travadas nas primeiras partidas até ele se refazer."),
        new("Prioridade Alta ou Tempo real para o jogo",
            "“O jogo passa na frente de tudo.”",
            "Tempo real pode travar mouse, teclado e áudio. Alta quase nunca muda o FPS: o Windows já favorece a janela em primeiro plano."),
        new("Mexer na BIOS por software",
            "“Otimiza sua BIOS com um clique.”",
            "Arriscado e diferente em cada placa. O que vale a pena (XMP/EXPO, Resizable BAR) o Afina detecta e explica como ligar você mesmo."),
        new("“+40% de FPS garantido”",
            "Promessa de site de booster.",
            "Num PC já em ordem, ajustes de Windows dão de 0 a 5%, mais no 1% low do que na média. Por isso o Afina mede antes e depois: você vê o número, não a promessa."),
    ];
}
