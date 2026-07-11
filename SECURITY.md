# Política de segurança

## Escopo

HXLLDEV Store é um laboratório local. Orders e Payments são confiáveis somente no loopback e com `HXLL_API_KEY` secreta. Kafka, PostgreSQL e Inventory não devem publicar portas fora da rede privada do Compose.

Não use esta arquitetura como autenticação multiusuário. Uso real precisa de identidade individual, autorização por objeto, TLS, gestão de segredos, auditoria, rate limiting e política de backup/retenção.

O dashboard nunca recebe a chave compartilhada da API. O backend emite uma sessão
efêmera `HttpOnly`, `SameSite=Strict`, valida origem/Fetch Metadata e mantém a chave
apenas no servidor para clientes de serviço. O frontend usa somente a mesma origem,
não chama Payments diretamente e renderiza apenas status allowlisted; payloads,
identificadores completos e erros internos não entram no DOM.

## Reporte

Não inclua segredos nem dados pessoais em issues públicas. Relate falhas de forma privada ao mantenedor, com versão, passos mínimos, impacto e evidências sanitizadas.

## Incidentes com dados pessoais

1. Conter o acesso, preservar evidências e trocar credenciais.
2. Registrar ciência, sistemas, dados/titulares afetados, controles e ações.
3. Avaliar risco relevante, especialmente para dados sensíveis, de vulneráveis, financeiros, de autenticação, sigilosos ou em larga escala.
4. Quando obrigatório, comunicar ANPD e titulares em até três dias úteis, conforme Resolução CD/ANPD nº 15/2024.
5. Manter o registro do incidente por pelo menos cinco anos.
6. Corrigir a causa e testar contra recorrência.

Regulamentação: https://www.gov.br/anpd/pt-br/acesso-a-informacao/institucional/atos-normativos/regulamentacoes_anpd
