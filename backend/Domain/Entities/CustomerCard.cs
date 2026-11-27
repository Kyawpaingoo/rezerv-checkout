namespace Domain.Entities
{
    public class CustomerCard
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string CustomerToken { get; set; }
        public string MaskedCardNo { get; set; }
        public DateTime CreatedAt { get; set; }

        public Customer Customer { get; set; }
    }
}
