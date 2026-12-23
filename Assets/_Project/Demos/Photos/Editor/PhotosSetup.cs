using CardboardXR.Demos;
using CardboardXR.Demos.Photos;
using UnityEngine;

namespace ProjectBootstrap
{
    // Photos: the app library entry and starter scene. It asks for hands because the wall is 6DoF and
    // a pinch there comes from hand tracking (the 3DoF pinch detector can't share the AR camera).
    // The photo library, thumbnails, Files picker and permission are native (Assets/Plugins/iOS).
    class PhotosSetup : DemoSetup
    {
        public override string Name => "Photos";
        public override int Order => 60;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "photos",
            Title = "Photos",
            Description = "Your photo library as a wall in your room. Walk up, look at a photo and pinch to open it, or import pictures from the Files app.",
            Tagline = "Your photos in your room",
            Icon = "photo",
            Tint = new Color(0.22f, 0.55f, 0.82f),
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.On, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            new GameObject("Photos Demo").AddComponent<PhotosDemo>();

            // What the demo shows in VR, which passthrough hides: a dark floor with a faint grid every
            // half meter, for a sense of space and scale.
            var environment = DemoAssets.Environment();
            var grid = StereoBuilder.SaveAsset(DemoAssets.CreateGridTexture(), $"{folder}/Grid.asset");
            const float floorSize = 30f;
            DemoAssets.Floor(environment.transform,
                StereoBuilder.CreateMaterial("Photos Floor", DemoAssets.Unlit, Color.white, grid, floorSize / 0.5f, folder), floorSize);
        }
    }
}
