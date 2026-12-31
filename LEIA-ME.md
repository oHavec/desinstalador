# Desinstalador

App para Windows 11 que lista os programas instalados, diz o que pode e o que não pode ser apagado e mostra o último uso.
Nesta versão (etapa 1) o app só lê informações. Nada é apagado e nada sai do computador.

- `src/Core`: classificação, último uso e regras de pastas (sem dependência do Windows, coberto por testes)
- `src/App`: janela WPF e leitura do registro, da Microsoft Store e do histórico de uso
- `tests`: `dotnet test tests`
- `./publicar.sh`: gera `publicado/Desinstalador.exe` (precisa do .NET SDK 10; também compila no Linux)

Último uso: UserAssist (aberto pelo usuário, data confirmada), BAM (atividade recente, data estimada) e processos em execução.
