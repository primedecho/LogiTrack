namespace LogiTrack.Api.Models;

/// <summary>
/// Represents a unique inventory record. Quantity is available stock, not an ordered amount.
/// </summary>
public class InventoryItem
{
    private int _itemId;
    private string _name = string.Empty;
    private int _quantity;
    private string _location = string.Empty;

    public InventoryItem()
    {
    }

    public InventoryItem(int itemId, string name, int quantity, string location)
    {
        ItemId = itemId;
        Name = name;
        Quantity = quantity;
        Location = location;
    }

    public int ItemId
    {
        get => _itemId;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ItemId), "ItemId must be greater than 0.");
            }

            _itemId = value;
        }
    }

    public string Name
    {
        get => _name;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Name is required.", nameof(Name));
            }

            _name = value.Trim();
        }
    }

    /// <summary>
    /// Available stock for this inventory record.
    /// </summary>
    public int Quantity
    {
        get => _quantity;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Quantity), "Quantity cannot be negative.");
            }

            _quantity = value;
        }
    }

    public string Location
    {
        get => _location;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Location is required.", nameof(Location));
            }

            _location = value.Trim();
        }
    }

    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    public string DisplayInfo()
    {
        return FormatDisplayInfo(Name, Quantity, Location);
    }

    public static string FormatDisplayInfo(string name, int quantity, string location)
    {
        return $"Item: {name} | Quantity: {quantity} | Location: {location}";
    }
}
