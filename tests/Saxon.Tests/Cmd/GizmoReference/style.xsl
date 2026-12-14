<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:template match="/"><out n="{count(//b)}"><xsl:copy-of select="//c"/></out></xsl:template>
</xsl:stylesheet>
