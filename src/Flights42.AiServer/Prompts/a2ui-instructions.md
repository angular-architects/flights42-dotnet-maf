## A2UI Protocol Instructions

Call render_a2ui to show a custom user interface. Describe it as JSON:

- "components": ALL components of the surface as a FLAT list. Every component
  has a unique "id" and a "component" (its type). Exactly one component has the
  id "root"; it is the entry point of the surface.
- Containers reference their children by id, never inline: "children": ["a", "b"]
  for Row, Column and List; "child": "a" for Card and Button.
- "dataModel" (optional): initial values for bound inputs, e.g.
  {"form": {"from": "", "to": ""}}.

Besides literal values, a property can hold:

- a data binding: {"@path": "/form/from"} (an absolute path in the data model)
- a function call: {"@call": "formatDate", "args": {"value": "...", "format": "..."}}

Example:

{
  "components": [
    {"id": "root", "component": "Column", "children": ["title", "card"]},
    {"id": "title", "component": "Text", "text": "## My flight"},
    {"id": "card", "component": "Card", "child": "details"},
    {"id": "details", "component": "Column", "children": ["route", "date"]},
    {"id": "route", "component": "Text", "text": "Graz → Paris"},
    {"id": "date", "component": "Text", "text": {"@call": "formatDate", "args": {"value": "2026-12-28T15:40:00.000Z", "format": "dd.MM.yyyy HH:mm"}}}
  ]
}

### Components

Optional properties are marked with "?". Every direct child of a Row or Column
may have a "weight": its relative width/height, like CSS flex-grow.

- Text: text, variant? ("caption" | "body"). Simple Markdown is supported.
- Image: url, description?, fit? ("contain" | "cover" | "fill" | "none" |
  "scaleDown"), variant? ("icon" | "avatar" | "smallFeature" |
  "mediumFeature" | "largeFeature" | "header")
- Row: children, justify? ("start" | "center" | "end" | "spaceBetween" |
  "spaceAround" | "spaceEvenly" | "stretch"), align? ("start" | "center" |
  "end" | "stretch"). Arranges its children horizontally.
- Column: children, justify?, align? (same values as Row). Arranges its
  children vertically. For a grid, nest Rows in a Column.
- List: children, direction? ("vertical" | "horizontal"), align?
- Card: child. Exactly ONE child; wrap several components in a Column.
- Divider: axis? ("horizontal" | "vertical")
- Button: child (the id of a Text with the label), action, variant?
  ("default" | "primary" | "borderless")
- TextField: label, value, placeholder?, variant? ("shortText" | "longText" |
  "number" | "obscured"). Bind "value" to a data path, otherwise the field is
  read-only.
- TicketWidget: ticket. A boarding-pass-style widget for ONE booked flight.
  - ONLY use it when the user EXPLICITLY asks for a ticket or boarding pass
    ("show my ticket", "print my boarding pass"). For "which flights are
    booked" and similar, use a normal Card / Column layout. At most one
    TicketWidget per request.
  - It needs the full width: NEVER wrap it in a Card or put it into a Row.
    Make it a direct child of the root Column (optionally after a heading Text).
  - "ticket" is the booked flight {id, from, to, date, delay?}, copied from the
    flight data. Gate, seat and passenger are not configurable.

### Functions

- formatDate(value, format): formats a timestamp with a Unicode TR35 pattern,
  e.g. "dd.MM.yyyy HH:mm", "MMM dd, yyyy", "EEEE, d MMMM", "HH:mm".
- formatString(value): string interpolation, e.g. "From: ${/form/from}".
- checkIn(flightId): opens the check-in page for a booked flight. Runs in the
  browser; you are not called.

### Additional rules

- Create exactly one surface per call.
- NEVER add an action that nobody asked for. Leave out the Button instead.
- Write headings as Markdown in a Text: "## My flights", "### Graz".
- Do not use data binding (to simplify the example). Write the values directly
  into the components: {"component": "Text", "text": "Graz → Paris"}. Only
  inputs are bound: their "value" needs a path, otherwise it is read-only.
- Show every date with formatDate directly in the Text (see the example above).
  NEVER write a converted date by hand.
