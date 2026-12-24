using System.IO;
using UnityEngine;

namespace DinnerRush.EditorTools
{
    /// <summary>Small helper for saving screenshots while building / testing the scene.</summary>
    public static class DinnerRushCapture
    {
        /// <summary>Renders the main camera (3D only, no UI) to a PNG file.</summary>
        public static void MainCamera(string path, int width = 1280, int height = 720)
        {
            Render(Camera.main, path, width, height);
        }

        /// <summary>Renders the scene from any viewpoint using a temporary copy of the main camera.</summary>
        public static void From(string path, Vector3 position, Vector3 lookAt, float fov = 40f, int width = 1280, int height = 720)
        {
            var go = new GameObject("TempCaptureCamera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.fieldOfView = fov;
            go.transform.position = position;
            go.transform.LookAt(lookAt);
            Render(cam, path, width, height);
            Object.DestroyImmediate(go);
        }

        static void Render(Camera cam, string path, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24);
            RenderTexture previousTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = previousTarget;
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
