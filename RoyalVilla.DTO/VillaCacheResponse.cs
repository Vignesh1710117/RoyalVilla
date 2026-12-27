using System;
using System.Collections.Generic;
using System.Text;

namespace RoyalVilla.DTO
{
    public class VillaCacheResponse
    {
        public List<VillaDTO> Villas { get; set; } = new();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int CurrentPage { get; set; }
        public int PageSize { get; set; }
    }
}
