namespace UI.Comms
{
    internal interface ICommView
    {
        void Show(CommMessage message);
        void Tick(float playbackTime, float elapsed);
        void Clear();
    }
}
