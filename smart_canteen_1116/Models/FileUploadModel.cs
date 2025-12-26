using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;



namespace smart_canteen_1116.Models
{

        public class FileUploadModel
        {
            [Required(ErrorMessage = "请选择文件")]
            [Display(Name = "Excel文件")]
            public IFormFile ExcelFile { get; set; }

            [Display(Name = "数据类型")]
            public UploadType UploadType { get; set; } = UploadType.Traffic;
        }

        public enum UploadType
        {
            Traffic,    // 人流量数据
            Sales,      // 销售数据
            Inventory   // 库存数据
        }
}
