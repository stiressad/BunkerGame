using UnityEngine;
using UnityEngine.UI;

namespace Sever
{
    public sealed class LockReadout : MaskableGraphic
    {
        static readonly int[] Masks = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
        string entry = "";
        bool rejected;

        public void SetEntry(string value, bool error)
        {
            if (value == entry && error == rejected) return;
            entry = value;
            rejected = error;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var origin = rectTransform.rect.min;
            for (int digit = 0; digit < 2; digit++)
            {
                int bits = digit < entry.Length ? Masks[entry[digit] - '0'] : 8;
                var cell = origin + new Vector2(3 + 48 * digit, 4);
                Segment(mesh,cell,0,49,true, bits,0);
                Segment(mesh,cell,29,25,false,bits,1);
                Segment(mesh,cell,29,1,false, bits,2);
                Segment(mesh,cell,0,0,true, bits,3);
                Segment(mesh,cell,0,1,false, bits,4);
                Segment(mesh,cell,0,25,false,bits,5);
                Segment(mesh,cell,0,24,true, bits,6);
            }
        }
        void Segment(VertexHelper mesh,Vector2 cell,float x,float y,bool horizontal,int mask,int bit)
        {
            Vector2 start = cell + new Vector2(x,y);
            Vector2 along = horizontal ? Vector2.right : Vector2.up;
            Vector2 normal = new Vector2(-along.y,along.x);
            float length = horizontal ? 29 : 23;
            Color32 lit = rejected ? new Color32(246,107,74,255) : new Color32(236,177,99,255);
            Color32 tint = (mask & (1 << bit)) != 0 ? lit : new Color32(58,62,47,255);
            int i=mesh.currentVertCount;
            void Point(float a,float b) => mesh.AddVert(start + along*a + normal*b,tint,Vector2.zero);
            Point(1,0); Point(3.8f,2.4f); Point(length-3.8f,2.4f);
            Point(length-1,0); Point(length-3.8f,-2.4f); Point(3.8f,-2.4f);
            for (int n=1;n<5;n++) mesh.AddTriangle(i,i+n,i+n+1);
        }
    }
}
