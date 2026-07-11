# HXLLDEV Store

[![CI](https://github.com/hxllzindev/hxlldev-store/actions/workflows/ci.yml/badge.svg)](https://github.com/hxllzindev/hxlldev-store/actions/workflows/ci.yml)

Visão geral
- Projeto composto por microserviços: Orders (ASP.NET Minimal API), Inventory (Spring Boot), Payments (Python).
- Comunicação entre serviços por eventos usando Kafka; eventos persistidos em Postgres (event store).
- Padrões principais: Saga para orquestração de transações distribuídas e Event Sourcing para histórico de eventos.
- Este projeto é uma simulação arquitetural de e-commerce distribuído, criada para demonstrar integração entre serviços, mensageria e consistência eventual em ambiente local com Docker.

Fluxo resumido (passo a passo)
1. O cliente cria um pedido via frontend (`POST /orders`). Se `customerId` não for enviado, o serviço aplica `demo-customer` como padrão.
2. O Orders service valida, persiste um `OrderEvent` no banco e publica um evento (`order-created`) no Kafka.
3. Inventory e Payments consomem o evento e executam suas ações (reservar estoque, processar pagamento).
4. O `SagaOrchestrator` coordena o fluxo, lidando com confirmações e compensações quando necessário.

- Tecnologias: C# (.NET / ASP.NET Minimal API), Java (Spring Boot), Python, Kafka, PostgreSQL, Docker, HTML/CSS/JS (frontend).

- Funcionalidades principais:
	- Criação de pedidos (`POST /orders`) com valor padrão de `customerId` = `demo-customer` quando não informado.
	- Event Sourcing: eventos de pedido persistidos em Postgres.
	- Orquestração via Saga: coordenação de reserva de estoque e processamento de pagamento.
	- Dashboard simples para criar pedidos e visualizar eventos de Orders e Payments.

O que este projeto demonstra:
- Modelagem de uma arquitetura distribuída orientada a eventos.
- Comunicação assíncrona entre microserviços com Kafka.
- Persistência de histórico de eventos por serviço.
- Orquestração de fluxo transacional usando Saga.
- Empacotamento e execução local com Docker Compose.
- Pipeline básico de CI com build/test dos serviços.

Limitações intencionais da simulação:
- O processamento de pagamento usa aprovação/rejeição simulada.
- O valor do pagamento é mockado no orquestrador.
- O estoque inicial usa produto de demonstração (`abc`).
- A autenticação usa uma chave local compartilhada; não representa contas, sessões ou autorização multiusuário.
- Não há observabilidade completa ou deploy em nuvem.
- Use apenas identificadores fictícios/pseudônimos. Não insira nome, e-mail, CPF, endereço, cartão ou outros dados reais.

Estrutura da aplicação

```text
hxlldev-store/
├── docker-compose.yml        # Orquestra todos os serviços, Kafka, ZooKeeper e PostgreSQL
├── init-databases.sql        # Cria os bancos usados pelos microserviços
├── orders-service/           # Serviço de pedidos em ASP.NET Minimal API
│   ├── Program.cs            # Endpoints HTTP, frontend estático e configuração principal
│   ├── Data/                 # DbContext do Event Store de pedidos
│   ├── Domain/               # Entidades de domínio do Orders
│   ├── Kafka/                # Producer Kafka e SagaOrchestrator
│   └── wwwroot/              # Dashboard web servido pelo Orders
├── inventory-service/        # Serviço de estoque em Spring Boot
│   └── src/                  # Código Java, consumidores Kafka e regras de estoque
├── payments-service/         # Serviço de pagamentos em Python/FastAPI
│   ├── main.py               # API HTTP, consumer Kafka e processamento de pagamentos
│   └── database.py           # Configuração SQLAlchemy e eventos de pagamento
└── UPDATE_DOCKER_FIXES.md    # Registro das correções aplicadas no runtime Docker
```

Responsabilidades principais:
- **Orders Service**: recebe pedidos, persiste eventos, publica `order-created` e orquestra a Saga.
- **Inventory Service**: consome eventos de pedido e reserva ou rejeita estoque.
- **Payments Service**: consome comandos de pagamento, registra eventos e publica aprovação ou rejeição.
- **Kafka**: transporta os eventos entre os microserviços.
- **PostgreSQL**: armazena os bancos separados de Orders, Inventory e Payments.

Como executar

```bash
cp .env.example .env
```

Substitua os dois valores por segredos aleatórios com pelo menos 24 caracteres e depois inicie:

```bash
docker-compose up -d --build
```

Se o volume PostgreSQL já existia antes da troca de senha, a senha gravada no banco precisa ser rotacionada. Em um ambiente de demonstração sem dados importantes, `docker-compose down -v` recria o banco, mas apaga todo o conteúdo local.

Pronto! Todos os serviços, banco de dados e message broker sobem em segundo plano via Docker Compose. Não é necessário abrir terminais separados para Orders, Inventory ou Payments.

Para verificar se tudo está rodando:

```bash
docker-compose ps
```

Resultado esperado:

```text
orders-service      Up   127.0.0.1:5106->5106/tcp
inventory-service   Up
payments-service    Up   127.0.0.1:8002->8002/tcp
kafka               Up
postgres            Up
zookeeper           Up
```

Acessos:
- **Orders**: http://localhost:5106 (dashboard com frontend incluído)
- **Payments**: http://localhost:8002

Orders e Payments ficam limitados ao loopback. Inventory, Kafka e PostgreSQL não publicam portas no host. Digite no dashboard a mesma `HXLL_API_KEY` configurada no arquivo `.env`.

Se `localhost` não responder no navegador, tente:

```text
http://127.0.0.1:5106
```

Para parar tudo:

```bash
docker-compose down
```

O projeto é intencionalmente compacto para demonstrar arquitetura distribuída, padrões de consistência e experiência prática com mensageria e persistência de eventos.

Privacidade e segurança:
- [PRIVACY.md](PRIVACY.md) descreve dados, minimização, retenção e direitos LGPD.
- [SECURITY.md](SECURITY.md) descreve limites, reporte e resposta a incidentes.
- [SECURITY_AUDIT.md](SECURITY_AUDIT.md) registra o teste e as correções verificadas.
