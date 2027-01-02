#if !UNITY_SERVER || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Vorne.Visual
{
    // Only the client scene pulls in the presentation catalogue.
    public sealed class HarborAssets:MonoBehaviour
    {
        public GameObject[] Models;
        public Material Ground;
        public Cubemap Sky;
        public Volume Air;
        public WaterSurface Ocean;
        public Light Sun;
        public Camera Camera;
        [HideInInspector] public Shader Capture;
        readonly Dictionary<string,GameObject> byName=new Dictionary<string,GameObject>();
        void Awake()
        {
            foreach(var m in Models)
                if(m)byName.Add(m.name,m);
        }
        public GameObject Get(string key)=>byName[key];
        public bool Contains(string key)=>byName.ContainsKey(key);
    }
}
#endif
