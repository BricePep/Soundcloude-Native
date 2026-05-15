using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace SoundCloudClient;

public class DragAdorner : Adorner
{
	private readonly UIElement _child;

	private double _offsetX;

	private double _offsetY;

	protected override int VisualChildrenCount => 1;

	public DragAdorner(UIElement adornedElement, UIElement dragContent)
		: base(adornedElement)
	{
		_child = dragContent;
		base.IsHitTestVisible = false;
	}

	public void SetPosition(double x, double y)
	{
		_offsetX = x;
		_offsetY = y;
		InvalidateVisual();
	}

	protected override Visual GetVisualChild(int index)
	{
		return _child;
	}

	protected override Size ArrangeOverride(Size finalSize)
	{
		_child.Arrange(new Rect(new Point(_offsetX, _offsetY), _child.DesiredSize));
		return finalSize;
	}

	protected override void OnRender(DrawingContext dc)
	{
		dc.PushOpacity(0.7);
		base.OnRender(dc);
		dc.Pop();
	}
}
