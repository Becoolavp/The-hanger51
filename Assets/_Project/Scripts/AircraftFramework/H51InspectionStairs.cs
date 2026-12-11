using UnityEngine;

namespace Hanger51.AircraftFramework
{
    // Portable, static-on-release game inspection stairs. No aircraft modification.
    public sealed class H51InspectionStairs : MonoBehaviour
    {
        public const float DeckHeight=2.45f;
        public const float Run=3.65f;
        public const float DeckLength=1.35f;
        public const float Width=1.20f;
        public Vector3 Handle => transform.TransformPoint(new Vector3(0,1,-Run*.5f-.32f));

        public static H51InspectionStairs Build(Vector3 position,Quaternion rotation,
            Material frame,Material tread,Material rubber)
        {
            var root=new GameObject("Portable inspection stairs");
            root.transform.SetPositionAndRotation(position,rotation);
            var stairs=root.AddComponent<H51InspectionStairs>();
            void Box(string name,Vector3 pos,Vector3 scale,Material material,bool solid=true)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name=name;go.transform.SetParent(root.transform,false);
                go.transform.localPosition=pos;go.transform.localScale=scale;
                go.GetComponent<Renderer>().sharedMaterial=material;
                if(!solid)go.GetComponent<Collider>().enabled=false;
            }
            void Bar(string name,Vector3 a,Vector3 b,float thickness,Material material,bool solid=true)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name=name;go.transform.SetParent(root.transform,false);
                go.transform.localPosition=(a+b)*.5f;
                go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
                go.transform.localScale=new Vector3(thickness,Vector3.Distance(a,b),thickness);
                go.GetComponent<Renderer>().sharedMaterial=material;
                if(!solid)go.GetComponent<Collider>().enabled=false;
            }
            const int steps=12;
            for(int i=0;i<steps;i++)
            {
                float y=DeckHeight*(i+1)/steps;
                float z=-Run*.5f+Run*(i+.5f)/steps;
                Box("Stair tread "+(i+1),new Vector3(0,y-.045f,z),
                    new Vector3(Width,.09f,Run/steps+.018f),tread,false);
            }
            // Continuous invisible walk surface keeps the existing character
            // controller from catching on individual tread edges.
            var ramp=new GameObject("Walkable ramp collision");
            ramp.transform.SetParent(root.transform,false);
            Vector3 start=new Vector3(0,0,-Run*.5f-.12f);
            Vector3 end=new Vector3(0,DeckHeight,Run*.5f);
            Vector3 delta=end-start;
            ramp.transform.localRotation=Quaternion.LookRotation(delta.normalized,Vector3.up);
            ramp.transform.localPosition=(start+end)*.5f-ramp.transform.localRotation*Vector3.up*.04f;
            var rc=ramp.AddComponent<BoxCollider>();
            rc.size=new Vector3(Width,.08f,delta.magnitude);
            Box("Inspection deck",new Vector3(0,DeckHeight-.065f,Run*.5f+DeckLength*.5f),
                new Vector3(Width,.13f,DeckLength),tread);
            foreach(float side in new[]{-1f,1f})
            {
                float x=side*(Width*.5f+.045f);
                Bar("Stair stringer",new Vector3(x,.13f,-Run*.5f),
                    new Vector3(x,DeckHeight-.14f,Run*.5f),.10f,frame);
                for(int i=0;i<=3;i++)
                {
                    float t=i/3f;float z=-Run*.5f+Run*t;float y=DeckHeight*t;
                    Bar("Rail post",new Vector3(x,y,z),new Vector3(x,y+.94f,z),.055f,frame);
                }
                Bar("Stair handrail",new Vector3(x,.94f,-Run*.5f),
                    new Vector3(x,DeckHeight+.94f,Run*.5f),.065f,frame);
                float far=Run*.5f+DeckLength;
                Bar("Deck rail",new Vector3(x,DeckHeight+.94f,Run*.5f),
                    new Vector3(x,DeckHeight+.94f,far),.065f,frame);
                Bar("Deck post",new Vector3(x,DeckHeight,far),
                    new Vector3(x,DeckHeight+.94f,far),.065f,frame);
                Bar("Deck support",new Vector3(x,.24f,far-.12f),
                    new Vector3(x,DeckHeight,far-.12f),.105f,frame);
                Bar("Lower frame",new Vector3(x,.25f,-Run*.5f),
                    new Vector3(x,.25f,far),.10f,frame);
                foreach(float z in new[]{-Run*.5f+.1f,far-.15f})
                {
                    var wheel=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name="Caster";wheel.transform.SetParent(root.transform,false);
                    wheel.transform.localPosition=new Vector3(x,.14f,z);
                    wheel.transform.localRotation=Quaternion.Euler(0,0,90);
                    wheel.transform.localScale=new Vector3(.28f,.055f,.28f);
                    wheel.GetComponent<Renderer>().sharedMaterial=rubber;
                    wheel.GetComponent<Collider>().enabled=false;
                }
            }
            // Side grips leave the stair entrance unobstructed. The front
            // center is open to allow player transfer onto a nearby game mesh.
            foreach(float side in new[]{-1f,1f})
            {
                float x=side*(Width*.5f+.045f);
                Bar("Push grip",new Vector3(x,.98f,-Run*.5f),
                    new Vector3(x,.98f,-Run*.5f-.30f),.07f,frame);
                Bar("Deck end rail",new Vector3(x,DeckHeight+.94f,Run*.5f+DeckLength),
                    new Vector3(side*.45f,DeckHeight+.94f,Run*.5f+DeckLength),.065f,frame);
            }
            return stairs;
        }

        public bool TryMove(Vector3 displacement,float yawDegrees=0)
        {
            if(displacement.sqrMagnitude<.000001f&&Mathf.Abs(yawDegrees)<.001f)return true;
            Quaternion nextRotation=Quaternion.AngleAxis(yawDegrees,Vector3.up)*transform.rotation;
            Vector3 nextPosition=transform.position+displacement;
            // Conservative envelope: do not push through aircraft, people or
            // other objects. Ignore our own pieces and the floor below .08 m.
            Vector3 localCenter=new Vector3(0,(DeckHeight+1f+.08f)*.5f,DeckLength*.5f);
            Vector3 half=new Vector3(Width*.5f+.15f,(DeckHeight+1f-.08f)*.5f,
                (Run+DeckLength)*.5f+.34f);
            var hits=Physics.OverlapBox(nextPosition+nextRotation*localCenter,
                half,nextRotation,~0,QueryTriggerInteraction.Ignore);
            foreach(var hit in hits)
                if(hit!=null && !hit.transform.IsChildOf(transform))return false;
            transform.SetPositionAndRotation(nextPosition,nextRotation);
            Physics.SyncTransforms();
            return true;
        }
    }
}
