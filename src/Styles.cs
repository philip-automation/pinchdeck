namespace Pinchdeck
{
    static class Styles
    {
        public const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Pill' TargetType='Border'>
    <Setter Property='Width' Value='300'/><Setter Property='Height' Value='38'/>
    <Setter Property='CornerRadius' Value='12'/>
    <Setter Property='Background' Value='#22FFFFFF'/><Setter Property='BorderBrush' Value='#38FFFFFF'/><Setter Property='BorderThickness' Value='1'/>
    <Setter Property='HorizontalAlignment' Value='Center'/><Setter Property='VerticalAlignment' Value='Top'/>
    <Setter Property='Cursor' Value='IBeam'/>
  </Style>
  <Style x:Key='Search' TargetType='TextBox'>
    <Setter Property='Foreground' Value='White'/><Setter Property='CaretBrush' Value='White'/><Setter Property='FontSize' Value='15'/>
    <Setter Property='SelectionBrush' Value='#80FFFFFF'/><Setter Property='MaxLength' Value='60'/>
    <Setter Property='ContextMenu' Value='{x:Null}'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='TextBox'>
        <Grid Background='Transparent'>
          <Grid.ColumnDefinitions><ColumnDefinition Width='38'/><ColumnDefinition/><ColumnDefinition Width='14'/></Grid.ColumnDefinitions>
          <Path Data='M 11,6 A 5,5 0 1 1 1,6 A 5,5 0 1 1 11,6 M 9.6,9.6 L 14,14' Stroke='#B0FFFFFF' StrokeThickness='1.7' StrokeStartLineCap='Round' StrokeEndLineCap='Round' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,8,0' IsHitTestVisible='False'/>
          <TextBlock x:Name='Ph' Grid.Column='1' Text='{TemplateBinding Tag}' Foreground='#90FFFFFF' VerticalAlignment='Center' Margin='2,0,0,0' Visibility='Collapsed' IsHitTestVisible='False'/>
          <ScrollViewer x:Name='PART_ContentHost' Grid.Column='1' VerticalAlignment='Center' Focusable='False' Background='Transparent'/>
        </Grid>
        <ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='Ph' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Menu' TargetType='ContextMenu'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='SnapsToDevicePixels' Value='True'/><Setter Property='HasDropShadow' Value='False'/>
    <Setter Property='Foreground' Value='White'/><Setter Property='FontSize' Value='13.5'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ContextMenu'>
        <Grid>
          <Border Margin='14' CornerRadius='12' Background='#F2262A31'>
            <Border.Effect><DropShadowEffect BlurRadius='16' ShadowDepth='3' Opacity='0.45'/></Border.Effect>
          </Border>
          <Border Margin='14' CornerRadius='12' BorderBrush='#3CFFFFFF' BorderThickness='1' Padding='5'>
            <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
          </Border>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Item' TargetType='MenuItem'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='Foreground' Value='White'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='MenuItem'>
        <Border x:Name='B' CornerRadius='8' Background='Transparent' Padding='12,7,18,7'><ContentPresenter ContentSource='Header'/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='B' Property='Background' Value='#2CFFFFFF'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.4'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Line' TargetType='Separator'>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Margin='10,5' Background='#24FFFFFF'/></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Button' TargetType='Button'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='Foreground' Value='White'/><Setter Property='FontSize' Value='13'/>
    <Setter Property='Height' Value='36'/><Setter Property='VerticalAlignment' Value='Center'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='B' CornerRadius='11' Background='#1CFFFFFF' BorderBrush='#24FFFFFF' BorderThickness='1' Padding='16,0'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#30FFFFFF'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#B49CFF'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='B' Property='Opacity' Value='0.7'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Primary' TargetType='Button'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='Foreground' Value='White'/><Setter Property='FontSize' Value='15'/><Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Height' Value='48'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='B' CornerRadius='15' Padding='22,0' BorderBrush='#50FFFFFF' BorderThickness='1'>
          <Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#7A5CFF' Offset='0'/><GradientStop Color='#C950E6' Offset='0.55'/><GradientStop Color='#FF6F91' Offset='1'/></LinearGradientBrush></Border.Background>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#B0FFFFFF'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#D0FFFFFF'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='B' Property='Opacity' Value='0.8'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Quiet' TargetType='Button'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='Foreground' Value='White'/><Setter Property='FontSize' Value='13.5'/><Setter Property='Opacity' Value='0.65'/>
    <Setter Property='Height' Value='36'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'><Border Background='Transparent' Padding='14,0'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>
    </Setter.Value></Setter>
    <Style.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='1'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='Opacity' Value='1'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='Round' TargetType='Button'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='Width' Value='40'/><Setter Property='Height' Value='40'/><Setter Property='Opacity' Value='0.5'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'><Border x:Name='B' CornerRadius='13' Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#22FFFFFF'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
    <Style.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.95'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='Segment' TargetType='RadioButton'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='Foreground' Value='White'/><Setter Property='FontSize' Value='13'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RadioButton'>
        <Border x:Name='B' CornerRadius='8.5' Background='Transparent' Padding='14,6'><ContentPresenter x:Name='C' Opacity='0.65'/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='C' Property='Opacity' Value='1'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='C' Property='Opacity' Value='1'/></Trigger>
          <Trigger Property='IsChecked' Value='True'><Setter TargetName='B' Property='Background' Value='#34FFFFFF'/><Setter TargetName='C' Property='Opacity' Value='1'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Switch' TargetType='CheckBox'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Grid Width='46' Height='28' Background='Transparent'>
          <Border x:Name='Off' CornerRadius='14' Background='#26FFFFFF' BorderBrush='#22FFFFFF' BorderThickness='1'/>
          <Border x:Name='On' CornerRadius='14' Opacity='0'><Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,0'><GradientStop Color='#7A5CFF' Offset='0'/><GradientStop Color='#B85CF5' Offset='1'/></LinearGradientBrush></Border.Background></Border>
          <Ellipse Width='22' Height='22' Fill='White' HorizontalAlignment='Left' Margin='3,0,0,0'><Ellipse.RenderTransform><TranslateTransform x:Name='T'/></Ellipse.RenderTransform></Ellipse>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='On' Property='Opacity' Value='1'/>
            <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='T' Storyboard.TargetProperty='X' To='18' Duration='0:0:0.16'/></Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='T' Storyboard.TargetProperty='X' To='0' Duration='0:0:0.16'/></Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Off' Property='BorderBrush' Value='#B49CFF'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Scroll' TargetType='ScrollViewer'>
    <Setter Property='VerticalScrollBarVisibility' Value='Auto'/><Setter Property='Focusable' Value='False'/>
    <Style.Resources>
      <Style TargetType='ScrollBar'>
        <Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/>
        <Setter Property='Template'><Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Margin='2,2,4,2' Background='#50FFFFFF'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid>
          </ControlTemplate>
        </Setter.Value></Setter>
      </Style>
    </Style.Resources>
  </Style>
</ResourceDictionary>";

        public const string Gear = "M12 15.5A3.5 3.5 0 0 1 8.5 12 3.5 3.5 0 0 1 12 8.5a3.5 3.5 0 0 1 3.5 3.5 3.5 3.5 0 0 1-3.5 3.5m7.43-2.53c.04-.32.07-.64.07-.97s-.03-.66-.07-1l2.11-1.63c.19-.15.24-.42.12-.64l-2-3.46c-.12-.22-.39-.31-.61-.22l-2.49 1c-.52-.39-1.06-.73-1.69-.98l-.37-2.65A.506.506 0 0 0 14 2h-4c-.25 0-.46.18-.5.42l-.37 2.65c-.63.25-1.17.59-1.69.98l-2.49-1c-.22-.09-.49 0-.61.22l-2 3.46c-.13.22-.07.49.12.64L4.57 11c-.04.34-.07.67-.07 1s.03.65.07.97l-2.11 1.66c-.19.15-.25.42-.12.64l2 3.46c.12.22.39.3.61.22l2.49-1.01c.52.4 1.06.74 1.69.99l.37 2.65c.04.24.25.42.5.42h4c.25 0 .46-.18.5-.42l.37-2.65c.63-.26 1.17-.59 1.69-.99l2.49 1.01c.22.08.49 0 .61-.22l2-3.46c.12-.22.07-.49-.12-.64z";
    }

    /// <summary>Pure grid arithmetic, kept apart so that it can be tested.</summary>
    static class Nav
    {
        public static int Next(int i, int d, int cols, int per, int count)
        {
            if (d == 1 || d == -1) return System.Math.Max(0, System.Math.Min(count - 1, i + d));
            int p = i / per, to = i + d;
            if (to < p * per || to >= (p + 1) * per) return i;      // the top or bottom row of a page
            if (to < count) return to;
            return (count - 1) / cols > i / cols ? count - 1 : i;   // a shorter last row: its last app
        }

        public static int SlotAt(double x, double y, double left, double top, double cw, double ch, int cols, int rows, int page, int count)
        {
            int c = System.Math.Max(0, System.Math.Min(cols - 1, (int)System.Math.Floor((x - left) / cw)));
            int r = System.Math.Max(0, System.Math.Min(rows - 1, (int)System.Math.Floor((y - top) / ch)));
            return System.Math.Max(0, System.Math.Min(count - 1, page * cols * rows + r * cols + c));
        }
    }
}
