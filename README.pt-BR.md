# Afina

Otimizador de Windows para jogos que só faz o que tem efeito comprovado, mostra o quanto esperar de cada ajuste e mede o FPS antes e depois.

## Telas

- **Início**: resumo do PC, checagem do Vanguard e do FACEIT (só leitura) e diagnóstico do que costuma custar FPS (Resizable BAR, Hz do monitor, RAM, driver, disco).
- **Ajustes**: 12 ajustes de energia, gráficos, mouse e sistema. Cada um tem um selo de evidência e volta ao valor de antes quando desligado.
- **Modo Jogo**: fecha os apps escolhidos e segura o timer do Windows em 0,5 ms enquanto está ligado. Ao desligar, reabre os apps.
- **Inicialização**: liga e desliga apps que abrem com o Windows, do mesmo jeito que o Gerenciador de Tarefas. Vanguard e Segurança do Windows ficam trancados.
- **Medir**: grava FPS médio, 1% low, 0,1% low e frame time com o Intel PresentMon. Também diz se o limite é a placa de vídeo ou o processador.
- **O que não fazemos**: o que os boosters vendem e por que o Afina não faz.

## Rodar

```powershell
powershell -ExecutionPolicy Bypass -File scripts\get-presentmon.ps1
dotnet build Afina.slnx
src\Afina.App\bin\Debug\net10.0-windows\Afina.exe
```

O Afina pede administrador (UAC) ao abrir. Se você recusar, ele abre em modo leitura. Para abrir direto em modo leitura, passe `--no-elevate`.

## Desfazer

- Antes do primeiro "Otimizar", o Afina cria um ponto de restauração do Windows.
- Cada ajuste guarda o valor original em `%LOCALAPPDATA%\Afina\backup.json` antes de mudar.
- "Desfazer tudo" volta só o que o Afina mudou.

## O que o Afina nunca faz

Não desliga VBS/HVCI, Secure Boot, TPM, Defender, Windows Update nem as proteções contra Spectre. Não limpa RAM nem registro, e não mexe na BIOS.

## Testes

```powershell
dotnet test Afina.slnx
```
