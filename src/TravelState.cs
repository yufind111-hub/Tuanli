namespace Tuanli {
    internal sealed partial class Brain {
        // Only the travel solver writes these channels. The renderer consumes them at any DPI.
        internal float Rest { get; set; }
        internal float Roll { get; set; }
        internal float ImpactSquash { get; set; }
        internal float Airborne { get; set; }
        internal bool Perched { get; set; }
    }
}
