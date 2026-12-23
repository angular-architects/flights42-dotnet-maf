namespace Flights42.AiServer.Bookings;

// The ids of the flights the (single demo) passenger has booked.
public class BookingStore
{
    private readonly HashSet<int> bookedIds = [1, 2, 50, 516];
    private readonly Lock gate = new();

    public int[] BookedIds
    {
        get
        {
            lock (gate)
            {
                return [.. bookedIds];
            }
        }
    }

    public bool IsBooked(int flightId)
    {
        lock (gate)
        {
            return bookedIds.Contains(flightId);
        }
    }

    public void Add(int flightId)
    {
        lock (gate)
        {
            bookedIds.Add(flightId);
        }
    }

    public void Remove(int flightId)
    {
        lock (gate)
        {
            bookedIds.Remove(flightId);
        }
    }
}
