package com.saga.inventory.service;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.saga.inventory.model.InventoryItem;
import com.saga.inventory.model.InventoryReservation;
import com.saga.inventory.repository.InventoryRepository;
import com.saga.inventory.repository.InventoryReservationRepository;
import org.springframework.kafka.annotation.KafkaListener;
import org.springframework.kafka.core.KafkaTemplate;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.util.UUID;
import java.util.Optional;

@Service
public class InventoryService {

    private final InventoryRepository repository;
    private final InventoryReservationRepository reservations;
    private final KafkaTemplate<String, String> kafkaTemplate;

    private final ObjectMapper mapper = new ObjectMapper();

    public InventoryService(
        InventoryRepository repository,
        InventoryReservationRepository reservations,
        KafkaTemplate<String, String> kafkaTemplate
    ) {
        this.repository = repository;
        this.reservations = reservations;
        this.kafkaTemplate = kafkaTemplate;
    }

    @KafkaListener(topics = "order-created", groupId = "inventory-group")
    @Transactional
    public void handleOrderCreated(String message) {
        try {
            if (message == null || message.length() > 16_384) {
                reject(null, "Mensagem inválida");
                return;
            }

            JsonNode node = mapper.readTree(message);
            String orderId = text(node, "orderId");
            UUID.fromString(orderId);
            JsonNode items = field(node, "items");

            if (!items.isArray() || items.size() != 1) {
                reject(orderId, "Pedido deve conter exatamente um item");
                return;
            }

            JsonNode itemNode = items.get(0);
            String productId = text(itemNode, "productId");
            int quantity = integer(itemNode, "quantity");

            if (!productId.matches("^[A-Za-z0-9_-]{1,64}$") || quantity < 1 || quantity > 100) {
                reject(orderId, "Item inválido");
                return;
            }

            if (reservations.existsById(orderId)) {
                return;
            }

            Optional<InventoryItem> optional = repository.findLockedByProductId(productId);

            if (optional.isPresent() && optional.get().getAvailableQuantity() >= quantity) {
                InventoryItem item = optional.get();
                item.setAvailableQuantity(item.getAvailableQuantity() - quantity);
                repository.save(item);
                reservations.save(new InventoryReservation(orderId, productId, quantity));

                String response = mapper.writeValueAsString(
                    mapper.createObjectNode().put("orderId", orderId)
                );
                kafkaTemplate.send("inventory-reserved", orderId, response);
                System.out.println("✅ Estoque reservado para pedido " + orderId);

            } else {
                reject(orderId, "Estoque insuficiente");
            }
        } catch (Exception e) {
            System.err.println("Pedido rejeitado por formato inválido");
        }
    }

    @KafkaListener(topics = "compensate-inventory", groupId = "inventory-group")
    @Transactional
    public void handleCompensation(String message) {
        try {
            if (message == null || message.length() > 4_096) {
                return;
            }

            JsonNode node = mapper.readTree(message);
            String orderId = text(node, "orderId");
            UUID.fromString(orderId);

            Optional<InventoryReservation> reservationOptional = reservations.findById(orderId);
            if (reservationOptional.isEmpty() || reservationOptional.get().isCompensated()) {
                return;
            }

            InventoryReservation reservation = reservationOptional.get();
            Optional<InventoryItem> optional = repository.findLockedByProductId(reservation.getProductId());
            if (optional.isPresent()) {
                InventoryItem item = optional.get();
                item.setAvailableQuantity(item.getAvailableQuantity() + reservation.getQuantity());
                repository.save(item);
                reservation.setCompensated(true);
                reservations.save(reservation);
                System.out.println("↩️ Estoque compensado para pedido " + orderId);
            }
        } catch (Exception e) {
            System.err.println("Compensação rejeitada por formato inválido");
        }
    }

    private void reject(String orderId, String reason) throws Exception {
        if (orderId == null || orderId.isBlank()) {
            return;
        }
        String response = mapper.writeValueAsString(
            mapper.createObjectNode().put("orderId", orderId).put("reason", reason)
        );
        kafkaTemplate.send("inventory-reservation-failed", orderId, response);
    }

    private JsonNode field(JsonNode node, String name) {
        JsonNode value = node.get(name);
        if (value == null) {
            String pascal = Character.toUpperCase(name.charAt(0)) + name.substring(1);
            value = node.get(pascal);
        }
        if (value == null) {
            throw new IllegalArgumentException("Campo ausente");
        }
        return value;
    }

    private String text(JsonNode node, String name) {
        JsonNode value = field(node, name);
        if (!value.isTextual()) {
            throw new IllegalArgumentException("Texto inválido");
        }
        return value.asText();
    }

    private int integer(JsonNode node, String name) {
        JsonNode value = field(node, name);
        if (!value.isIntegralNumber() || !value.canConvertToInt()) {
            throw new IllegalArgumentException("Inteiro inválido");
        }
        return value.intValue();
    }
}
