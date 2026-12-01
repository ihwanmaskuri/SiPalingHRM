namespace OrangeHRM.Core;

/// <summary>Dilempar service bila input melanggar aturan bisnis (ditampilkan ke user, bukan error 500).</summary>
public class BusinessRuleException(string message) : Exception(message);
