using CardboardXR.Demos;
using CardboardXR.Demos.Screen;
using UnityEngine;

namespace ProjectBootstrap
{
    // PC Screen: its app library entry and its starter scene (see DemoSetup). The build adds the
    // entry and makes the scene once, then never overwrites either. Hands are on because the wall
    // is 6DoF and its buttons use hand pinches (DemoRequirements).
    class ScreenSetup : DemoSetup
    {
        public override string Name => "Screen";
        public override int Order => 70;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "screen",
            Title = "PC Screen",
            Description = "Your PC's screen, live in the room. Run the CardboardXR Screen app on your Windows PC and enter the IP address it shows.",
            Tagline = "Your PC screen in your room",
            Icon = "computer",
            Tint = new Color(0.24f, 0.48f, 0.66f),
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.On, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            new GameObject("Screen Demo").AddComponent<ScreenDemo>();

            // What the demo shows in VR, which passthrough hides: a dark floor with a faint grid every
            // half meter, for a sense of space and scale.
            var environment = DemoAssets.Environment();
            var grid = StereoBuilder.SaveAsset(DemoAssets.CreateGridTexture(), $"{folder}/Grid.asset");
            const float floorSize = 30f;
            DemoAssets.Floor(environment.transform,
                StereoBuilder.CreateMaterial("Screen Floor", DemoAssets.Unlit, Color.white, grid, floorSize / 0.5f, folder), floorSize);
        }
    }
}
