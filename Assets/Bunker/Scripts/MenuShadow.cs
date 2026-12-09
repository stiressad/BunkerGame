using UnityEngine;
using UnityEngine.UI;

namespace Sever
{
    public sealed class MenuShadow : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r=rectTransform.rect;
            void Column(float t,byte alpha)
            {
                float x=Mathf.Lerp(r.xMin,r.xMax,t);
                var color=new Color32(8,10,9,alpha);
                int i=mesh.currentVertCount;
                mesh.AddVert(new Vector2(x,r.yMin),color,Vector2.zero);
                mesh.AddVert(new Vector2(x,r.yMax),color,Vector2.zero);
                if(i==0) return;
                mesh.AddTriangle(i-2,i-1,i+1); mesh.AddTriangle(i-2,i+1,i);
            }
            Column(0,248); Column(.27f,238); Column(.48f,178); Column(.77f,32); Column(1,12);
        }
    }
}
