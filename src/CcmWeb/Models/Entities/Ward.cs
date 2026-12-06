using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Ward
{
    public int WardCode { get; set; }

    public int ProvinceCode { get; set; }

    public string WardName { get; set; } = null!;

    public string DivisionType { get; set; } = null!;

    public bool IsActive { get; set; }

    public virtual ICollection<Customer> Customers { get; set; } = new List<Customer>();

    public virtual Province ProvinceCodeNavigation { get; set; } = null!;
}
