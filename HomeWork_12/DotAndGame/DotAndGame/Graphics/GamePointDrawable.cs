using DotAndGame.Shared;

namespace DotAndGame.Graphics;

public class GamePointDrawable : IDrawable
{
    public IReadOnlyList<GamePoint> Points { get; set; } = Array.Empty<GamePoint>();
    
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(dirtyRect);
        
        foreach (GamePoint point in Points)
        {
            canvas.FillColor = Color.FromArgb(point.Color);

            float x = point.X * dirtyRect.Width;
            float y = point.Y * dirtyRect.Height;

            canvas.FillCircle(x, y, 7);
        }
    }
}