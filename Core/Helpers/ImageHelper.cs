using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Helpers
{
    public static class ImageHelper
    {
        public static Bitmap Load(string filename)
        {
            byte[] content = FileHelper.Load(filename);
            using (MemoryStream ms = new MemoryStream(content))
            {
                return Image.FromStream(ms) as Bitmap;
            }
        }
    }
}
