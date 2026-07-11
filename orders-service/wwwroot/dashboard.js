"use strict";

let lastOrderId = null;
const orderForm = document.getElementById("orderForm");
const orderResult = document.getElementById("orderResult");
const orderStatus = document.getElementById("orderStatus");
const refreshButton = document.getElementById("refreshButton");

const setMessage = (target, message) => {
    target.replaceChildren(document.createTextNode(message));
};

const badgeClass = (eventType) => {
    if (eventType === "PedidoConfirmado") return "badge success";
    if (eventType === "PedidoCancelado") return "badge failure";
    return "badge";
};

const friendlyEvent = (eventType) => {
    const allowed = {
        PedidoCriado: "Pedido criado",
        PedidoConfirmado: "Pedido confirmado",
        PedidoCancelado: "Pedido cancelado",
    };
    return allowed[eventType] || "Atualizacao de processamento";
};

const renderTimeline = (events) => {
    if (!Array.isArray(events) || events.length === 0) {
        setMessage(orderStatus, "Nenhuma atualizacao disponivel ainda.");
        return;
    }

    const table = document.createElement("table");
    table.className = "timeline";
    const header = document.createElement("tr");
    for (const label of ["Data/Hora", "Servico", "Status"]) {
        const cell = document.createElement("th");
        cell.scope = "col";
        cell.textContent = label;
        header.appendChild(cell);
    }
    const head = document.createElement("thead");
    head.appendChild(header);
    table.appendChild(head);

    const body = document.createElement("tbody");
    for (const event of events.slice(0, 20)) {
        const row = document.createElement("tr");
        const time = document.createElement("td");
        const service = document.createElement("td");
        const status = document.createElement("td");
        const badge = document.createElement("span");
        const parsedDate = new Date(event.timestamp);
        time.textContent = Number.isNaN(parsedDate.getTime()) ? "Indisponivel" : parsedDate.toLocaleString();
        service.textContent = "Orders";
        badge.className = badgeClass(event.eventType);
        badge.textContent = friendlyEvent(event.eventType);
        status.appendChild(badge);
        row.append(time, service, status);
        body.appendChild(row);
    }
    table.appendChild(body);
    orderStatus.replaceChildren(table);
};

const refreshStatus = async () => {
    if (!lastOrderId) {
        setMessage(orderStatus, "Crie um pedido sintetico primeiro.");
        return;
    }
    setMessage(orderStatus, "Consultando status...");
    try {
        const response = await fetch(`/orders/${encodeURIComponent(lastOrderId)}`, {
            headers: { Accept: "application/json" },
            credentials: "same-origin",
        });
        if (!response.ok) {
            setMessage(orderStatus, response.status === 404 ? "Pedido nao encontrado." : "Status indisponivel.");
            return;
        }
        renderTimeline(await response.json());
    } catch {
        setMessage(orderStatus, "Status indisponivel. Tente novamente.");
    }
};

orderForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const productId = document.getElementById("productId").value.trim();
    const quantity = Number.parseInt(document.getElementById("quantity").value, 10);
    if (!/^[A-Za-z0-9_-]{1,64}$/.test(productId) || quantity < 1 || quantity > 100) {
        setMessage(orderResult, "Use somente um produto sintetico valido e quantidade entre 1 e 100.");
        return;
    }

    setMessage(orderResult, "Enviando pedido...");
    try {
        const response = await fetch("/orders", {
            method: "POST",
            credentials: "same-origin",
            headers: { "Content-Type": "application/json", Accept: "application/json" },
            body: JSON.stringify({ customerId: "demo-customer", items: [{ productId, quantity }] }),
        });
        if (!response.ok) {
            setMessage(orderResult, response.status === 401 ? "Sessao local expirada. Recarregue a pagina." : "Pedido recusado.");
            return;
        }
        const data = await response.json();
        if (typeof data.orderId !== "string") throw new Error("invalid response");
        lastOrderId = data.orderId;
        setMessage(orderResult, `Pedido sintetico criado (${data.orderId.slice(0, 8)}).`);
        window.setTimeout(refreshStatus, 1200);
    } catch {
        setMessage(orderResult, "Nao foi possivel criar o pedido. Tente novamente.");
    }
});

refreshButton.addEventListener("click", refreshStatus);
