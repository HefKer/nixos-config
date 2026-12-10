"""The attention queue: agent items and stored items merged, ranked by band, then oldest first.
A failed command leads its band until skipped; a seen agent goes behind everything unseen in it."""

from . import agents as agent_items
from . import commands, herdr, messages


def ranked(items):
    return sorted(items, key=lambda item: (item["band"], not (item.get("failed") and not item.get("skipped")), bool(item.get("seen")), item["order"]))


def build(state, live_agents, now, busy=herdr.background_busy, unreachable=()):
    """Every open item, ranked; the agent marks in `state` are brought up to date on the way."""
    agent_items.observe(state.agents, live_agents, now, unreachable)
    return ranked(agent_items.items(state.agents, live_agents, busy) + messages.items(state) + commands.items(state))


def requeue(state, item, now):
    """Puts an item behind its band peers."""
    records = {"agent": state.agents, "message": state.messages, "command": state.commands}[item["kind"]]
    record = records.get(item["id"])
    if record is not None:
        record["order"] = now
        if item["kind"] == "command":
            record["skipped"] = True
    item["order"] = now
