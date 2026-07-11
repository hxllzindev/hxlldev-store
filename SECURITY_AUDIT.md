# Auditoria de segurança — 11 de julho de 2026

## Complemento de frontend

O dashboard deixou de solicitar/expor `HXLL_API_KEY`, chamar Payments no navegador e
renderizar payloads de eventos. A autenticação local agora usa cookie efêmero HttpOnly
com verificação de mesma origem, e a consulta retorna somente tipo de evento e horário.
Testes estáticos impedem regressão de credenciais, dados pessoais, erros crus e sinks
HTML no frontend.

## Resultado

O repositório foi revisado como uma demonstração local, não como uma plataforma de comércio multiusuário. Foram validados seis candidatos: cinco falhas exploráveis foram corrigidas e uma advertência de dependência sem caminho executável foi eliminada pela remoção do pacote não utilizado.

## Falhas corrigidas

| ID | Risco antes da correção | Correção verificada |
| --- | --- | --- |
| HXLL-001 | Quantidade negativa aumentava o estoque | Validação entre 1 e 100 no Orders e no consumidor Inventory |
| HXLL-002 | Repetição de compensação aumentava estoque indefinidamente | Reserva persistente ligada ao pedido, quantidade exata e compensação idempotente |
| HXLL-003A | Qualquer processo podia criar pedidos | `X-API-Key` obrigatória, comparação em tempo constante e chave mínima de 24 caracteres |
| HXLL-003B | Consulta anônima expunha eventos de pedidos | Proteção da rota de leitura pela mesma credencial local |
| HXLL-004 | Consulta anônima expunha eventos de pagamento | Autenticação e validação estrita do identificador do pedido |
| HXLL-005 | PostgreSQL usava credencial previsível e porta publicada | Senha obrigatória fora do Git e banco restrito à rede privada do Compose |
| HXLL-006 | Pacote OpenAPI transitivo aparecia em alerta de DoS | Dependência não utilizada removida; rescan .NET sem vulnerabilidades conhecidas |

Também foram adicionados limites de corpo e mensagem, validação de esquema, respostas sem detalhes internos, cabeçalhos HTTP defensivos, CORS restrito, portas HTTP apenas no loopback e usuários não-root nos três containers da aplicação.

## Dependências

- Payments: o primeiro `pip-audit` encontrou nove vulnerabilidades conhecidas no conjunto FastAPI 0.104.1 / Starlette 0.27.0. As dependências foram atualizadas e o segundo scan retornou `No known vulnerabilities found`.
- Inventory: Spring Boot foi atualizado de 3.2.5 para 4.1.0, Java para 21 e a integração Kafka passou a usar o starter oficial do Boot 4.
- Orders: build Release limpo e `dotnet list package --vulnerable --include-transitive` sem pacotes vulneráveis nas fontes atuais.

## Evidências de teste

- `dotnet build --configuration Release`: sucesso, zero warnings e zero erros.
- `mvn test`: três testes, zero falhas e zero erros, incluindo quantidade negativa e repetição de compensação.
- `pip-audit -r requirements.txt`: nenhuma vulnerabilidade conhecida após a atualização.
- `scripts/security-smoke.sh`: acesso anônimo retorna 401 e quantidade negativa autenticada retorna 400.
- Teste Kafka interno: mensagem com quantidade `-5` não alterou o estoque e não criou reserva.
- Teste de repetição: duas compensações idênticas restauraram exatamente uma unidade e marcaram a reserva como compensada.
- Teste de rede: portas 5432 e 9092 não ficaram acessíveis no host; somente 5106 e 8002 foram publicadas em `127.0.0.1`.
- Containers Orders, Inventory e Payments executaram com UID não-root.

## LGPD e limite de uso

O projeto agora documenta minimização, finalidade, retenção, direitos do titular e resposta a incidentes em `PRIVACY.md` e `SECURITY.md`. Isso reduz risco, mas não transforma a demonstração em um sistema pronto para dados pessoais reais.

Antes de produção ainda seriam necessários identidade por usuário, autorização por objeto, TLS, cofre de segredos, rate limiting, trilha de auditoria, política operacional de retenção/backup e processo formal do controlador. Até lá, use apenas identificadores fictícios ou pseudônimos e nunca nome, e-mail, CPF, endereço ou dados financeiros reais.

## Escopo e método

A revisão cobriu os arquivos-fonte e configurações executáveis do checkout, fluxos HTTP, eventos Kafka, persistência, containers, exposição de rede e dependências diretas/transitivas disponíveis aos scanners. Arquivos gerados de build foram excluídos. O ambiente não permitiu os seis workers independentes do modo exaustivo; por isso, o trabalho foi executado como auditoria padrão de passagem única com validação dinâmica direcionada.
