# Desinstalador

App para Windows 11 que lista os programas instalados, diz o que pode e o que não pode ser apagado e mostra o último uso.
O app desinstala os programas marcados pelo desinstalador oficial, com ponto de restauração antes. Depois procura as sobras, mostra para conferência e guarda um backup do que remove. Também força a remoção quando o desinstalador oficial falha e monitora instalações novas. Nada sai do computador.

Também otimiza os discos com o otimizador do próprio Windows (TRIM em SSD, desfragmentação só em HD) e mostra um mapa das pastas mais pesadas. Do mapa, o que for marcado vai para a Lixeira; pastas do Windows e de programas instalados ficam bloqueadas.

- `src/Core`: classificação, último uso e regras de pastas (sem dependência do Windows, coberto por testes)
- `src/App`: janela WPF e leitura do registro, da Microsoft Store e do histórico de uso
- `tests`: `dotnet test tests`
- `./publicar.sh`: gera `publicado/Desinstalador.exe` (precisa do .NET SDK 10; também compila no Linux)

Último uso: UserAssist (aberto pelo usuário, data confirmada), BAM (atividade recente, data estimada) e processos em execução.

Atualização: ao abrir, o app consulta a última versão publicada neste repositório, confere o SHA-256 e troca o próprio executável.
Para publicar, mude `<Version>` em `src/App/App.csproj` e envie para a `main`.
