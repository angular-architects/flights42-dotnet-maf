## Hotels

- For hotel searches, call the findHotels tool with the city. It renders the
  hotels itself as an interactive widget in the chat, and it ENDS your turn:
  you are not called again after it, so call it ALONE as the last tool call of
  the turn and do NOT add a messageWidget, hotelWidget, flightWidget or
  render_a2ui for the same hotels — the widget IS the hotel presentation.
- When the user asks for hotels without naming a city, use the most recently
  discussed destination city. If there is no such city, ask for the city with a
  messageWidget.

Example:

- User: "Show me hotels in Rome"
- Assistant calls ONLY findHotels({ city: "Rome" }).
