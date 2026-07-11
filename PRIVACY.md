# Privacidade e LGPD

Este repositório é uma demonstração local. Ele não deve receber dados pessoais reais. Use somente identificadores fictícios ou pseudônimos, como `demo-customer`.

## Dados tratados

- Orders armazena identificador pseudônimo, produto, quantidade, estado e horário.
- Payments armazena pedido, valor simulado, resultado e transação fictícia.
- Inventory armazena produto, quantidade e reservas ligadas ao pedido.
- O sistema não precisa de nome, e-mail, CPF, endereço, geolocalização, senha, cartão, conta bancária ou dado pessoal sensível.

Antes de qualquer uso real, o controlador deve documentar finalidade e base legal, informar o titular e coletar apenas o necessário. Consentimento não deve ser usado automaticamente quando outra base legal for aplicável.

## Proteções

- APIs protegidas por chave local.
- Portas públicas limitadas a `127.0.0.1`; banco, Kafka e Inventory ficam na rede privada.
- Segredos ficam em `.env`, que não é versionado.
- Entradas têm formato, quantidade e tamanho limitados.
- Erros não expõem detalhes internos.
- Reservas e compensações de estoque são idempotentes.

## Retenção e direitos

Em uso real, defina prazos por categoria e elimine ou anonimize dados quando a finalidade terminar, salvo obrigação legal. O controlador precisa oferecer canal para confirmação, acesso, correção, informação sobre compartilhamento, portabilidade quando aplicável, anonimização/bloqueio/eliminação, revogação de consentimento e revisão de decisões automatizadas.

Referências oficiais:
- LGPD: https://www2.camara.leg.br/legin/fed/lei/2018/lei-13709-14-agosto-2018-787077-normaatualizada-pl.html
- Direitos: https://www.gov.br/anpd/pt-br/assuntos/titular-de-dados-1/direito-dos-titulares
- Guia de segurança: https://www.gov.br/anpd/pt-br/centrais-de-conteudo/materiais-educativos-e-publicacoes/processo-guia-orientativo-sobre-seguranca-da-informacao-para-agentes-de-tratamento-de-pequeno-porte.pdf

