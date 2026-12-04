namespace Vision.Desktop.ViewModels;

// Element de liste deroulante : libelle affiche + valeur
public record Option<T>(string Label, T Value)
{
    public override string ToString() => Label;
}
