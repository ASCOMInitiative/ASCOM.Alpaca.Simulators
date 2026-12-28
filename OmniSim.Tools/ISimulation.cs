namespace ASCOM.Simulators
{
    public interface ISimulation
    {
        void LoadSettings();

        void ResetSettings();

        string GetXMLProfile();
    }
}