using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Province
{
    public int ProvinceCode { get; set; }

    public string ProvinceName { get; set; } = null!;

    public string DivisionType { get; set; } = null!;

    public bool IsActive { get; set; }

    public virtual ICollection<Customer> Customers { get; set; } = new List<Customer>();

    public virtual ICollection<Ward> Wards { get; set; } = new List<Ward>();
}
