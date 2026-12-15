using System.ComponentModel.DataAnnotations;

namespace RPG_Sheet_characters_admin.Models
{
    public class LoginModel
    {

        [Required(ErrorMessage = "A senha é obrigatória.")]
        [StringLength(100, ErrorMessage = "A senha excede o tamanho máximo permitido.")]
        [DataType(DataType.Password)]
        public string Senha { get; set; } = string.Empty;

        [Required(ErrorMessage = "O usuário é obrigatório.")]
        [StringLength(50, ErrorMessage = "O usuário deve ter no máximo 50 caracteres.")]
        public string Usuario { get; set; } = string.Empty;
    }
}
