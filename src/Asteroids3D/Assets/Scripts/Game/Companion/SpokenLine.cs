namespace Game.Companion
{
    public readonly struct SpokenLine
    {
        public readonly string Id;
        public readonly string Speaker;
        public readonly string Text;

        public SpokenLine(string id, string speaker, string text)
        {
            Id = id;
            Speaker = speaker;
            Text = text;
        }
    }
}
