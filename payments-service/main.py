import json
import os
import random
import secrets
import threading
import uuid
from datetime import datetime
from fastapi import Depends, FastAPI, Header, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from confluent_kafka import Producer, Consumer
from database import SessionLocal, PaymentEvent

app = FastAPI()

API_KEY = os.environ.get("HXLL_API_KEY", "")
if len(API_KEY) < 24:
    raise RuntimeError("HXLL_API_KEY must contain at least 24 characters")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["http://localhost:5106", "http://127.0.0.1:5106"],
    allow_credentials=False,
    allow_methods=["GET"],
    allow_headers=["X-API-Key", "Content-Type"],
)

# Configurar produtor Kafka
KAFKA_BOOTSTRAP_SERVERS = os.getenv("KAFKA_BOOTSTRAP_SERVERS", "localhost:9092")
producer = Producer({'bootstrap.servers': KAFKA_BOOTSTRAP_SERVERS})

def save_event(order_id: str, event_type: str, data: dict):
    """Salva evento de pagamento no PostgreSQL"""
    db = SessionLocal()
    try:
        evt = PaymentEvent(
            order_id=order_id,
            event_type=event_type,
            data=json.dumps(data),
            timestamp=datetime.utcnow()
        )
        db.add(evt)
        db.commit()
        print(f"💾 Evento salvo: {event_type} - Pedido {order_id}")
    except Exception as e:
        print(f"Erro ao salvar evento: {e}")
        db.rollback()
    finally:
        db.close()

def consume_payment_commands():
    """Thread que consome comandos de pagamento do Kafka"""
    consumer = Consumer({
        'bootstrap.servers': KAFKA_BOOTSTRAP_SERVERS,
        'group.id': 'payments-group',
        'auto.offset.reset': 'earliest'
    })
    consumer.subscribe(['payment-commands'])
    print("💳 Serviço de pagamentos aguardando comandos...")

    while True:
        msg = consumer.poll(1.0)
        if msg is None:
            continue
        if msg.error():
            print(f"Erro no consumidor: {msg.error()}")
            continue

        try:
            if len(msg.value()) > 16_384:
                continue
            data = json.loads(msg.value().decode('utf-8'))
            order_id = data['orderId']
            amount = data.get('amount', 0)
            uuid.UUID(order_id)
            if not isinstance(amount, (int, float)) or isinstance(amount, bool) or amount <= 0 or amount > 1_000_000:
                raise ValueError("invalid amount")

            print(f"💰 Processando pagamento: Pedido {order_id}, Valor R${amount}")

            # Salvar evento de recebimento
            save_event(order_id, "PaymentCommandReceived", data)

            # Simular aprovação (80% chance de sucesso)
            if random.random() < 0.8:
                # Pagamento aprovado
                event = {
                    'orderId': order_id,
                    'status': 'approved',
                    'transactionId': f"txn_{order_id[:8]}"
                }
                save_event(order_id, "PaymentApproved", event)
                producer.produce(
                    'payment-approved',
                    key=order_id,
                    value=json.dumps(event).encode('utf-8')
                )
                producer.flush()
                print(f"✅ Pagamento APROVADO: Pedido {order_id}")

            else:
                # Pagamento recusado
                event = {
                    'orderId': order_id,
                    'status': 'rejected',
                    'reason': 'Saldo insuficiente'
                }
                save_event(order_id, "PaymentRejected", event)
                producer.produce(
                    'payment-rejected',
                    key=order_id,
                    value=json.dumps(event).encode('utf-8')
                )
                producer.flush()
                print(f"❌ Pagamento RECUSADO: Pedido {order_id}")

        except Exception as e:
            print(f"Erro ao processar pagamento: {e}")

# Iniciar thread consumidora
thread = threading.Thread(target=consume_payment_commands, daemon=True)
thread.start()

@app.get("/")
def root():
    return {"service": "payments-service", "status": "running"}

def require_api_key(x_api_key: str = Header(default="")):
    if not secrets.compare_digest(API_KEY, x_api_key):
        raise HTTPException(status_code=401, detail="Credencial inválida")

@app.get("/payments/{order_id}")
def get_payment_events(order_id: str, _: None = Depends(require_api_key)):
    """Consulta eventos de pagamento de um pedido"""
    try:
        uuid.UUID(order_id)
    except ValueError as exc:
        raise HTTPException(status_code=400, detail="order_id inválido") from exc

    db = SessionLocal()
    try:
        events = db.query(PaymentEvent)\
            .filter(PaymentEvent.order_id == order_id)\
            .order_by(PaymentEvent.timestamp)\
            .all()
        
        return {
            "order_id": order_id,
            "events": [
                {
                    "event_type": e.event_type,
                    "data": json.loads(e.data) if e.data else {},
                    "timestamp": e.timestamp.isoformat()
                }
                for e in events
            ]
        }
    finally:
        db.close()
