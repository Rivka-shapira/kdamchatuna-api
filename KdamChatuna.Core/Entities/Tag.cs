namespace KdamChatuna.Core.Entities;

public class Tag
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    // היחס ההפוך — many-to-many
    public ICollection<Vendor> Vendors { get; set; } = new List<Vendor>();
}