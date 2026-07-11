package com.saga.inventory.service;

import com.saga.inventory.model.InventoryItem;
import com.saga.inventory.model.InventoryReservation;
import com.saga.inventory.repository.InventoryRepository;
import com.saga.inventory.repository.InventoryReservationRepository;
import org.junit.jupiter.api.Test;
import org.springframework.kafka.core.KafkaTemplate;

import java.util.Optional;

import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.*;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

class InventoryServiceSecurityTests {
    private final InventoryRepository inventory = mock(InventoryRepository.class);
    private final InventoryReservationRepository reservations = mock(InventoryReservationRepository.class);
    @SuppressWarnings("unchecked")
    private final KafkaTemplate<String, String> kafka = mock(KafkaTemplate.class);
    private final InventoryService service = new InventoryService(inventory, reservations, kafka);

    @Test
    void rejectsNegativeQuantityWithoutChangingStock() {
        service.handleOrderCreated("""
            {"orderId":"11111111-1111-1111-1111-111111111111","items":[{"productId":"abc","quantity":-5}]}
            """);

        verify(inventory, never()).save(any());
        verify(reservations, never()).save(any());
        verify(kafka).send(eq("inventory-reservation-failed"), eq("11111111-1111-1111-1111-111111111111"), any());
    }

    @Test
    void compensationUsesReservationQuantityAndCannotReplay() {
        InventoryItem item = new InventoryItem("abc", 95);
        InventoryReservation reservation =
            new InventoryReservation("11111111-1111-1111-1111-111111111111", "abc", 5);

        when(reservations.findById(reservation.getOrderId()))
            .thenReturn(Optional.of(reservation));
        when(inventory.findLockedByProductId("abc")).thenReturn(Optional.of(item));

        String event = """
            {"orderId":"11111111-1111-1111-1111-111111111111"}
            """;
        service.handleCompensation(event);
        service.handleCompensation(event);

        verify(inventory, times(1)).save(item);
        verify(reservations, times(1)).save(reservation);
        assertEquals(100, item.getAvailableQuantity());
        assertTrue(reservation.isCompensated());
    }
}
